namespace Robbiblubber.Util.LocalOllama;

using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.Versioning;
using System.Security;

using Microsoft.Win32;



/// <summary>This class locates the Windows CLI and installs Ollama for the current user.</summary>
[SupportedOSPlatform("windows")]
internal static class _WindowsSetup
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Official Windows installer download address.</summary>
	private const string _INSTALLER_URL = "https://ollama.com/download/OllamaSetup.exe";


	/// <summary>Windows uninstall registry key for the Ollama installer.</summary>
	private const string _REGISTRATION = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\{44E83376-CE68-45EB-8FC1-393500EB558C}_is1";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shared HTTP client for downloading the official installer.</summary>
	private static readonly HttpClient _DownloadClient = new();



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Locates the Windows CLI.</summary>
	/// <returns>Returns the absolute path to the executable, or <c>null</c> if unavailable.</returns>
	internal static string? _FindCli()
	{
		foreach(string? i in _GetInstallationFolders())
		{
			if(string.IsNullOrWhiteSpace(i)) { continue; }
			string directory = Environment.ExpandEnvironmentVariables(i.Trim().Trim('"'));
			if(!Path.IsPathFullyQualified(directory)) { continue; }
			string rval = Path.Combine(directory, "ollama.exe");
			if(File.Exists(rval)) { return rval; }
		}
		return null;
	}


	/// <summary>Enumerates the registered and conventional installation directories.</summary>
	/// <returns>Returns the candidate directories in search order.</returns>
	private static IEnumerable<string?> _GetInstallationFolders()
	{
		foreach(RegistryHive i in new[] { RegistryHive.CurrentUser, RegistryHive.LocalMachine })
		{
			foreach(RegistryView j in new[] { RegistryView.Registry64, RegistryView.Registry32 })
			{
				using RegistryKey root = RegistryKey.OpenBaseKey(i, j);
				using RegistryKey? key = root.OpenSubKey(_REGISTRATION);
				yield return key?.GetValue("InstallLocation") as string;
				yield return key?.GetValue("Inno Setup: App Path") as string;
			}
		}

		yield return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
			"Programs", "Ollama");
		foreach(string i in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator)) { yield return i; }
	}


	/// <summary>Acquires the per-user setup lock.</summary>
	/// <param name="token">Token used to cancel the operation.</param>
	/// <returns>Returns the file stream that holds the lock until disposed.</returns>
	/// <exception cref="IOException">The setup files could not be accessed.</exception>
	/// <exception cref="UnauthorizedAccessException">Windows denied access to the setup files.</exception>
	/// <exception cref="OperationCanceledException">Cancellation was requested.</exception>
	internal static async Task<FileStream> _AcquireLockAsync(CancellationToken token)
	{
		string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
			"robbiblubber.org", "LocalOllama");
		string path = Path.Combine(folder, "setup.lock");

		Directory.CreateDirectory(folder);
		while(true)
		{
			token.ThrowIfCancellationRequested();
			try { return new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); }
			catch (IOException ex) when ((ex.HResult & 0xffff) is 32 or 33)
			{
				await Task.Delay(250, token).ConfigureAwait(false);
			}
		}
	}


	/// <summary>Downloads, verifies and runs the Windows installer.</summary>
	/// <remarks>Once launched, the installer is allowed to finish before the setup lock is released.</remarks>
	/// <param name="progress">Optional observer for setup stages and byte counts.</param>
	/// <param name="token">Token used to cancel the operation.</param>
	/// <returns>Returns a task that completes after installation.</returns>
	/// <exception cref="HttpRequestException">The HTTP request failed.</exception>
	/// <exception cref="IOException">The setup files could not be accessed.</exception>
	/// <exception cref="UnauthorizedAccessException">Windows denied access to the setup files.</exception>
	/// <exception cref="SecurityException">The installer signature or publisher could not be verified.</exception>
	/// <exception cref="Win32Exception">Windows could not start the required process.</exception>
	/// <exception cref="OperationCanceledException">Cancellation was requested.</exception>
	internal static async Task _InstallAsync(IProgress<OllamaSetupProgress>? progress, CancellationToken token)
	{
		DirectoryInfo folder = Directory.CreateTempSubdirectory("Robbiblubber-Ollama-");
		string installer = Path.Combine(folder.FullName, "OllamaSetup.exe");
		try
		{
			await _DownloadAsync(installer, progress, token).ConfigureAwait(false);
			// Keep the verified bytes locked against replacement until setup exits.
			using FileStream guard = File.Open(installer, FileMode.Open, FileAccess.Read, FileShare.Read);
			progress?.Report(new(OllamaSetupStage.VERIFYING));
			await _VerifyPublisherAsync(installer, token).ConfigureAwait(false);

			token.ThrowIfCancellationRequested();
			progress?.Report(new(OllamaSetupStage.INSTALLING));
			ProcessStartInfo start = new ProcessStartInfo(installer, "/VERYSILENT /NORESTART /SUPPRESSMSGBOXES")
			{
				UseShellExecute = false,
				WorkingDirectory = folder.FullName
			};
			using Process setup = Process.Start(start) ?? throw new IOException("Could not launch the Ollama installer.");
			// Once started, finish this install before releasing the cross-process lock.
			await setup.WaitForExitAsync().ConfigureAwait(false);
			if(setup.ExitCode != 0) { throw new IOException($"Ollama setup exited with code {setup.ExitCode}."); }
			token.ThrowIfCancellationRequested();
		}
		finally
		{
			try { folder.Delete(true); }
			catch (IOException) { /* Scanner or installer may temporarily hold a file. */ }
			catch (UnauthorizedAccessException) { /* Cleanup must not hide the setup result. */ }
		}
	}


	/// <summary>Checks the Authenticode signature and the installer publisher.</summary>
	/// <param name="installer">Local installer filename.</param>
	/// <param name="token">Token used to cancel the operation.</param>
	/// <returns>Returns a task that completes after verification.</returns>
	/// <exception cref="SecurityException">The installer signature or publisher could not be verified.</exception>
	/// <exception cref="Win32Exception">Windows could not start the required process.</exception>
	/// <exception cref="OperationCanceledException">Cancellation was requested.</exception>
	private static async Task _VerifyPublisherAsync(string installer, CancellationToken token)
	{
		string powershell = Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe");
		ProcessStartInfo start = new ProcessStartInfo(powershell) { UseShellExecute = false, CreateNoWindow = true };
		start.ArgumentList.Add("-NoProfile");
		start.ArgumentList.Add("-NonInteractive");
		start.ArgumentList.Add("-Command");
		start.ArgumentList.Add("""
			$ErrorActionPreference = 'Stop'
			$sig = Get-AuthenticodeSignature -LiteralPath $env:ROBBIBLUBBER_OLLAMA_SETUP
			if ($sig.Status -ne 'Valid' -or $sig.SignerCertificate.Subject -notmatch '(^|,\s*)O=Ollama Inc\.(,|$)') { exit 1 }
			exit 0
			""");
		start.Environment["ROBBIBLUBBER_OLLAMA_SETUP"] = installer;
		using Process process = Process.Start(start) ?? throw new IOException("Could not verify the Ollama installer.");
		await process.WaitForExitAsync(token).ConfigureAwait(false);
		if(process.ExitCode != 0)
		{
			throw new SecurityException("Ollama installer verification failed. Expected a valid Authenticode signature from Ollama Inc.");
		}
	}


	/// <summary>Downloads the Windows installer to a new file.</summary>
	/// <param name="path">Destination filename.</param>
	/// <param name="progress">Optional observer for setup stages and byte counts.</param>
	/// <param name="token">Token used to cancel the operation.</param>
	/// <returns>Returns a task that completes after the installer has been written.</returns>
	/// <exception cref="EndOfStreamException">The download was empty or incomplete.</exception>
	/// <exception cref="HttpRequestException">The HTTP request failed.</exception>
	/// <exception cref="IOException">The setup files could not be accessed.</exception>
	/// <exception cref="UnauthorizedAccessException">Windows denied access to the setup files.</exception>
	/// <exception cref="OperationCanceledException">Cancellation was requested.</exception>
	private static async Task _DownloadAsync(string path, IProgress<OllamaSetupProgress>? progress, CancellationToken token)
	{
		int count;

		progress?.Report(new(OllamaSetupStage.DOWNLOADING));
		using HttpResponseMessage response = await _DownloadClient.GetAsync(_INSTALLER_URL, HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false);
		response.EnsureSuccessStatusCode();
		long? total = response.Content.Headers.ContentLength;
		using Stream source = await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
		using FileStream target = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 65536, true);
		byte[] buffer = new byte[131072];
		long received = 0;
		Stopwatch timer = Stopwatch.StartNew();
		while((count = await source.ReadAsync(buffer.AsMemory(), token).ConfigureAwait(false)) > 0)
		{
			await target.WriteAsync(buffer.AsMemory(0, count), token).ConfigureAwait(false);
			received += count;
			if(timer.ElapsedMilliseconds >= 200)
			{
				progress?.Report(new(OllamaSetupStage.DOWNLOADING, received, total));
				timer.Restart();
			}
		}
		if(received == 0 || (total.HasValue && received != total.Value))
		{
			throw new EndOfStreamException("The installer download was incomplete.");
		}
		progress?.Report(new(OllamaSetupStage.DOWNLOADING, received, total));
	}
}
