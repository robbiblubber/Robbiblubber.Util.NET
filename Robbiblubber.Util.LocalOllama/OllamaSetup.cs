namespace Robbiblubber.Util.LocalOllama;

using System.ComponentModel;
using System.Diagnostics;
using System.Net.Sockets;
using System.Security;
using System.Text.Json;



/// <summary>This class connects to a local Ollama server and manages setup on Windows.</summary>
public sealed class OllamaSetup
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shared HTTP client for checking local endpoints.</summary>
	private static readonly HttpClient _ProbeClient = new(new HttpClientHandler { UseProxy = false, AllowAutoRedirect = false })
	{
		Timeout = TimeSpan.FromSeconds(5),
		MaxResponseContentBufferSize = 4 * 1024 * 1024
	};



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Local HTTP server root.</summary>
	private readonly Uri _BaseAddress;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="baseAddress">Loopback HTTP server root. Defaults to <c>http://127.0.0.1:11434/</c>.</param>
	/// <exception cref="ArgumentException">The address is not an absolute loopback HTTP origin.</exception>
	public OllamaSetup(Uri? baseAddress = null)
	{
		_BaseAddress = baseAddress ?? new Uri("http://127.0.0.1:11434/");
		if(!_BaseAddress.IsAbsoluteUri || _BaseAddress.Scheme != Uri.UriSchemeHttp ||
			!_BaseAddress.IsLoopback || _BaseAddress.AbsolutePath != "/" ||
			_BaseAddress.UserInfo.Length != 0 || _BaseAddress.Query.Length != 0 ||
			_BaseAddress.Fragment.Length != 0)
		{
			throw new ArgumentException("Expected a local HTTP server root, for example http://127.0.0.1:11434/.", nameof(baseAddress));
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Locates the installed Windows CLI.</summary>
	/// <returns>Returns the executable path, or <c>null</c> if unavailable.</returns>
	public static string? FindInstallation()
	{
		return OperatingSystem.IsWindows() ? _WindowsSetup._FindCli() : null;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Checks the API without starting or installing Ollama.</summary>
	/// <param name="cancellationToken">Token used to cancel the operation.</param>
	/// <returns>Returns the connection, or <c>null</c> when the connection is refused.</returns>
	/// <exception cref="HttpRequestException">The HTTP request failed.</exception>
	/// <exception cref="InvalidDataException">The endpoint returned an invalid model list.</exception>
	/// <exception cref="TimeoutException">The local API did not respond in time.</exception>
	/// <exception cref="OperationCanceledException">Cancellation was requested.</exception>
	public async Task<OllamaConnection?> TryConnectAsync(CancellationToken cancellationToken = default)
	{
		try
		{
			using HttpResponseMessage response = await _ProbeClient.GetAsync(new Uri(_BaseAddress, "api/tags"), cancellationToken).ConfigureAwait(false);
			response.EnsureSuccessStatusCode();
			using JsonDocument json = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(cancellationToken).ConfigureAwait(false));
			if(json.RootElement.ValueKind != JsonValueKind.Object ||
				!json.RootElement.TryGetProperty("models", out JsonElement models) || models.ValueKind != JsonValueKind.Array)
			{
				throw new InvalidDataException("Expected the Ollama model list at /api/tags.");
			}

			List<string> names = new List<string>();
			foreach(JsonElement i in models.EnumerateArray())
			{
				if(i.ValueKind != JsonValueKind.Object || !i.TryGetProperty("name", out JsonElement name) ||
					name.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(name.GetString()))
				{
					throw new InvalidDataException("Invalid model name in the Ollama response.");
				}
				names.Add(name.GetString()!);
			}
			return new OllamaConnection(_BaseAddress, names);
		}
		catch (HttpRequestException ex) when (ex.InnerException is SocketException { SocketErrorCode: SocketError.ConnectionRefused })
		{
			cancellationToken.ThrowIfCancellationRequested();
			return null;
		}
		catch (JsonException ex)
		{
			throw new InvalidDataException("The endpoint returned invalid Ollama JSON.", ex);
		}
		catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested)
		{
			throw new TimeoutException("The local API did not respond in time.", ex);
		}
	}


	/// <summary>Connects to Ollama and starts the Windows server when necessary.</summary>
	/// <remarks>Concurrent setup operations share a per-user lock. Cancellation during installation is reported after the installer exits.</remarks>
	/// <param name="installIfMissing">Allow installation on Windows if the executable cannot be found.</param>
	/// <param name="progress">Optional observer for setup stages and installer download progress.</param>
	/// <param name="cancellationToken">Token used to cancel the operation.</param>
	/// <returns>Returns the verified connection.</returns>
	/// <exception cref="PlatformNotSupportedException">Automatic setup was needed outside Windows.</exception>
	/// <exception cref="FileNotFoundException">The CLI was not found and installation was disabled or did not supply it.</exception>
	/// <exception cref="IOException">Setup or startup failed.</exception>
	/// <exception cref="UnauthorizedAccessException">Windows denied access to the setup files.</exception>
	/// <exception cref="Win32Exception">Windows could not start the CLI or installer.</exception>
	/// <exception cref="SecurityException">The installer signature or publisher could not be verified.</exception>
	/// <exception cref="HttpRequestException">The HTTP request failed.</exception>
	/// <exception cref="InvalidDataException">The endpoint returned an invalid model list.</exception>
	/// <exception cref="TimeoutException">The local API did not respond in time.</exception>
	/// <exception cref="OperationCanceledException">Cancellation was requested.</exception>
	public async Task<OllamaConnection> EnsureConnectedAsync(bool installIfMissing = false, IProgress<OllamaSetupProgress>? progress = null, CancellationToken cancellationToken = default)
	{
		OllamaConnection? rval = await TryConnectAsync(cancellationToken).ConfigureAwait(false);
		if(rval != null) { return rval; }
		if(!OperatingSystem.IsWindows())
		{
			throw new PlatformNotSupportedException("Automatic setup requires Windows. Start Ollama and retry.");
		}

		using FileStream setupLock = await _WindowsSetup._AcquireLockAsync(cancellationToken).ConfigureAwait(false);
		rval = await TryConnectAsync(cancellationToken).ConfigureAwait(false);
		if(rval != null) { return rval; }

		string? cli = _WindowsSetup._FindCli();
		if(cli == null)
		{
			if(!installIfMissing)
			{
				throw new FileNotFoundException("Ollama is not installed. Enable installIfMissing to install it.");
			}

			await _WindowsSetup._InstallAsync(progress, cancellationToken).ConfigureAwait(false);
			rval = await TryConnectAsync(cancellationToken).ConfigureAwait(false);
			if(rval != null) { return rval; }
			cli = _WindowsSetup._FindCli() ?? throw new FileNotFoundException("Setup finished but ollama.exe was not found.");
		}

		cancellationToken.ThrowIfCancellationRequested();
		progress?.Report(new(OllamaSetupStage.STARTING));
		ProcessStartInfo start = new ProcessStartInfo(cli) { UseShellExecute = false, CreateNoWindow = true };
		start.ArgumentList.Add("serve");
		start.Environment["OLLAMA_HOST"] = _BaseAddress.Host + ":" + _BaseAddress.Port;
		using Process server = Process.Start(start) ?? throw new IOException("Could not start Ollama.");
		progress?.Report(new(OllamaSetupStage.WAITING_FOR_API));
		Stopwatch timer = Stopwatch.StartNew();
		Stopwatch? exited = null;
		while(timer.Elapsed < TimeSpan.FromSeconds(60))
		{
			try
			{
				rval = await TryConnectAsync(cancellationToken).ConfigureAwait(false);
				if(rval != null) { return rval; }
			}
			catch (TimeoutException)
			{
				// A starting server can accept TCP before it can answer HTTP.
			}
			if(server.HasExited)
			{
				// The Windows app may be starting its own server on the same port.
				exited ??= Stopwatch.StartNew();
				if(exited.Elapsed >= TimeSpan.FromSeconds(3))
				{
					throw new IOException($"Ollama exited with code {server.ExitCode} before its API became available.");
				}
			}
			await Task.Delay(250, cancellationToken).ConfigureAwait(false);
		}
		throw new TimeoutException($"Ollama did not become ready at {_BaseAddress} within 60 seconds.");
	}
}
