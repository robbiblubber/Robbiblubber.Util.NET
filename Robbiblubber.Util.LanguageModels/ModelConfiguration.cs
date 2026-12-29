namespace Robbiblubber.Util.LanguageModels;

using System.Net.Http.Headers;
using System.Security.Cryptography;

using Microsoft.Extensions.AI;

using Robbiblubber.Util.LocalOllama;



/// <summary>This class stores the model selection for the current user's desktop applications.</summary>
/// <remarks>Each provider retains its own settings. Settings use DDN with optional password encryption.</remarks>
public sealed class ModelConfiguration
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Optional application-specific path supplied by the host.</summary>
	private string? _ApplicationFile;


	/// <summary>Application settings observed at load time.</summary>
	private byte[]? _ApplicationSnapshot;


	/// <summary>Shared settings observed at load time.</summary>
	private byte[]? _SharedSnapshot;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static properties                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the shared per-user configuration file.</summary>
	internal static string _SharedFile
	{
		get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.Create), "robbiblubber.org", "LanguageModels", "settings.dat"); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Validates and normalizes a provider base address.</summary>
	/// <param name="value">Provider endpoint.</param>
	/// <param name="allowHttp">Whether HTTP is allowed for network addresses.</param>
	/// <returns>Returns an absolute base address ending in a slash.</returns>
	private static Uri _BaseAddress(string value, bool allowHttp)
	{
		if(!Uri.TryCreate(value, UriKind.Absolute, out Uri? address) ||
		   address.Host.Length == 0 || (address.Scheme != Uri.UriSchemeHttps &&
		   !(address.Scheme == Uri.UriSchemeHttp && (allowHttp || address.IsLoopback))) ||
		   address.UserInfo.Length != 0 || address.Query.Length != 0 || address.Fragment.Length != 0)
		{
			throw new ArgumentException(allowHttp ? "Enter an HTTP or HTTPS Ollama address." : "Use an HTTPS API base address, or HTTP on loopback.");
		}
		return new Uri(address.AbsoluteUri.TrimEnd('/') + "/");
	}


	/// <summary>Creates an HTTP client for a validated provider base address.</summary>
	/// <param name="address">Normalized provider address.</param>
	/// <returns>Returns a caller-owned HTTP client.</returns>
	private static HttpClient _CreateClient(Uri address)
	{
		return new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseProxy = !address.IsLoopback })
		{
			BaseAddress = address
		};
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the current settings, including files being replaced by another application.</summary>
	/// <param name="path">Settings file path.</param>
	/// <returns>Returns the settings or null on first use.</returns>
	internal static byte[]? _Read(string path)
	{
		try
		{
			using FileStream stream = new(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
			using MemoryStream buffer = new();
			stream.CopyTo(buffer);
			return buffer.ToArray();
		}
		catch(FileNotFoundException) { return null; }
		catch(DirectoryNotFoundException) { return null; }
	}

	/// <summary>Locks a settings file for changes by cooperating applications.</summary>
	/// <param name="path">Settings file path.</param>
	/// <returns>Returns a lock that must be disposed after writing.</returns>
	internal static FileStream _Lock(string path)
	{
		Directory.CreateDirectory(Path.GetDirectoryName(path)!);
		return new FileStream(path + ".lock", FileMode.OpenOrCreate, FileAccess.Write, FileShare.None);
	}


	/// <summary>Verifies that another application has not modified or replaced the settings.</summary>
	/// <param name="path">Settings file path.</param>
	/// <param name="snapshot">Expected file contents, or null for an absent file.</param>
	internal static void _CheckSnapshot(string path, byte[]? snapshot)
	{
		byte[]? latest = _Read(path);
		if((latest is null) != (snapshot is null) || !(snapshot ?? []).AsSpan().SequenceEqual(latest ?? []))
		{
			throw new InvalidOperationException("The configuration was changed by another application. Reopen the dialog.");
		}
	}

	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the base URL for inference calls.</summary>
	/// <returns>Returns the effective API base URL.</returns>
	private Uri _EffectiveBaseAddress()
	{
		return UseOllama ? new Uri(_BaseAddress(OllamaAddress, true), "v1/") : _BaseAddress(ApiAddress, false);
	}


	/// <summary>Gets the authorization header for the active provider.</summary>
	/// <returns>Returns the header value if a key is set.</returns>
	private AuthenticationHeaderValue? _Authorization()
	{
		return UseOllama || string.IsNullOrWhiteSpace(ApiKey) ? null : new("Bearer", ApiKey);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets whether a stored key could not be read in the current environment.</summary>
	internal bool _StoredApiKeyUnavailable { get; set; }




	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Makes an editable copy without changing the caller's current configuration.</summary>
	/// <returns>Returns an editable copy.</returns>
	internal ModelConfiguration _Copy()
	{
		return (ModelConfiguration) MemberwiseClone();
	}


	/// <summary>Checks whether the endpoint can be managed as a local Ollama installation.</summary>
	/// <param name="value">Endpoint address as entered in the dialog.</param>
	/// <returns>Returns true for an HTTP loopback server root.</returns>
	internal static bool _IsLocalOllama(string value)
	{
		return Uri.TryCreate(value, UriKind.Absolute, out Uri? address) && address.IsLoopback &&
			   address.Scheme == Uri.UriSchemeHttp && address.AbsolutePath == "/";
	}


	/// <summary>Creates a client for the native Ollama server API.</summary>
	/// <returns>Returns a caller-owned HTTP client.</returns>
	internal HttpClient _CreateOllamaClient()
	{
		return _CreateClient(_BaseAddress(OllamaAddress, true));
	}


	/// <summary>Validates the selected provider and its address.</summary>
	internal void _Validate()
	{
		if(!Enum.IsDefined(Provider)) { throw new InvalidOperationException("Select a supported model provider."); }
		if(!UseOllama && string.IsNullOrWhiteSpace(Model)) { throw new InvalidOperationException("A model name is required."); }
		if(Provider == ModelProvider.GITHUB_COPILOT) { return; }
		using HttpClient validation = CreateHttpClient();
	}




	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the selected provider.</summary>
	public ModelProvider Provider { get; set; }

	/// <summary>Gets or sets whether the Ollama profile is selected. Setting false selects the OpenAI-compatible profile.</summary>
	public bool UseOllama
	{
		get { return Provider == ModelProvider.OLLAMA; }
		set { Provider = value ? ModelProvider.OLLAMA : ModelProvider.OPENAI_COMPATIBLE; }
	}

	/// <summary>Gets the inference protocol for the selected provider.</summary>
	public ModelApiType ApiType
	{
		get { return Provider == ModelProvider.GITHUB_COPILOT ? ModelApiType.GITHUB_COPILOT : ModelApiType.OPENAI_COMPATIBLE; }
	}

	/// <summary>Gets the model ID for the selected provider.</summary>
	public string Model
	{
		get
		{
			return Provider switch
			{
				ModelProvider.OLLAMA => OllamaModel,
				ModelProvider.GITHUB_COPILOT => CopilotModel,
				_ => ApiModel
			};
		}
	}

	/// <summary>Gets or sets the local Ollama server root.</summary>
	public string OllamaAddress
	{
		get; set;
	} = "http://127.0.0.1:11434/";

	/// <summary>Gets or sets the selected Ollama model name. An empty name saves the local connection without selecting a model.</summary>
	public string OllamaModel
	{
		get; set;
	} = string.Empty;

	/// <summary>Gets or sets the OpenAI-compatible API base address including its version path.</summary>
	public string ApiAddress
	{
		get; set;
	} = "https://api.openai.com/v1/";

	/// <summary>Gets or sets the remote model ID.</summary>
	public string ApiModel
	{
		get; set;
	} = string.Empty;

	/// <summary>Gets or sets the user's optional API key.</summary>
	public string ApiKey
	{
		get; set;
	} = string.Empty;

	/// <summary>Gets or sets the selected GitHub Copilot model ID.</summary>
	public string CopilotModel { get; set; } = string.Empty;

	/// <summary>Gets or sets the GitHub user name of the Copilot account, an empty string for the default account of the Copilot runtime.</summary>
	/// <remarks>Several accounts can be signed in at the same time. For a host other than GitHub.com, the name is followed by "@" and the host.</remarks>
	public string CopilotAccount { get; set; } = string.Empty;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the settings file of a tool. A tool reads it with <c>Load(GetToolFile(tool))</c>, which falls back to the shared settings
	/// while the file does not exist. The <c>llmcfg</c> command edits it with <c>--tool</c>.</summary>
	/// <param name="tool">Tool name, e.g. <c>docw</c>: letters, digits, '.', '_' and '-'.</param>
	/// <returns>Returns the full path of the tool settings file.</returns>
	/// <exception cref="ArgumentException">The tool name is empty or contains other characters.</exception>
	public static string GetToolFile(string tool)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(tool);
		if(!tool.All(m => char.IsAsciiLetterOrDigit(m) || (m == '.') || (m == '_') || (m == '-')) || tool.StartsWith('.'))
		{
			throw new ArgumentException("Use letters, digits, '.', '_' and '-' for the tool name.", nameof(tool));
		}
		return Path.Combine(Path.GetDirectoryName(_SharedFile)!, "tools", tool.ToLowerInvariant() + ".dat");
	}


	/// <summary>Loads the shared configuration or creates initial settings on first use.</summary>
	/// <returns>Returns an editable configuration.</returns>
	public static ModelConfiguration Load()
	{
		return Load(null);
	}


	/// <summary>Loads application settings when present, otherwise the shared settings.</summary>
	/// <param name="applicationFile">Optional file chosen by the host application.</param>
	/// <param name="requestPassword">Called when the selected file is password-protected. Return null to cancel.</param>
	/// <returns>Returns the effective configuration or the default configuration if no file exists.</returns>
	/// <exception cref="CryptographicException">The file requires a password or could not be decrypted.</exception>
	/// <exception cref="OperationCanceledException">The password prompt was cancelled.</exception>
	public static ModelConfiguration Load(string? applicationFile, Func<string?>? requestPassword = null)
	{
		string sharedFile = _SharedFile;
		string? path = applicationFile == null ? null : Path.GetFullPath(applicationFile);
		if(string.Equals(path, sharedFile, StringComparison.OrdinalIgnoreCase))
		{
			throw new ArgumentException("Use a separate file for application-specific settings.", nameof(applicationFile));
		}
		byte[]? application = path == null ? null : _Read(path);
		byte[]? shared = _Read(sharedFile);
		byte[]? snapshot = application ?? shared;
		ModelConfiguration rval = new();
		if(snapshot != null)
		{
			rval = _ModelSettingsFile._Decode(snapshot, requestPassword, out _);
		}
		rval._ApplicationFile = path;
		rval._ApplicationSnapshot = application;
		rval._SharedSnapshot = shared;
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Writes the shared configuration as unencrypted DDN.</summary>
	public void Save()
	{
		Save(true);
	}


	/// <summary>Writes the configuration to the selected scope.</summary>
	/// <param name="shared">True to share between applications, false for the host application only.</param>
	/// <param name="password">Optional non-empty password for the saved file.</param>
	/// <exception cref="InvalidOperationException">A required value is missing or the file has changed since loading.</exception>
	public void Save(bool shared, string? password = null)
	{
		_Validate();
		if(password?.Length == 0) { throw new ArgumentException("Enter a password.", nameof(password)); }
		string path = shared ? _SharedFile :
							   _ApplicationFile ?? throw new InvalidOperationException("The application must supply a settings file.");
		using FileStream guard = _Lock(path);
		_CheckSnapshot(path, shared ? _SharedSnapshot : _ApplicationSnapshot);

		byte[] snapshot = _ModelSettingsFile._Write(path, this, password);
		if(shared) { _SharedSnapshot = snapshot; }
		else { _ApplicationSnapshot = snapshot; }
	}


	/// <summary>Prepares the configured Ollama endpoint and selected model.</summary>
	/// <param name="status">Optional callback for status and download progress.</param>
	/// <param name="lookUp">Optional localization callback.</param>
	/// <param name="token">Cancellation token.</param>
	/// <returns>Returns a task that completes after model preparation.</returns>
	public async Task PrepareAsync(Action<string>? status, Func<string, string, string>? lookUp, CancellationToken token)
	{
		_Validate();
		if(!UseOllama) { return; }

		string T(string key, string fallback) => lookUp?.Invoke("llm:" + key, fallback) ?? fallback;
		if(!_IsLocalOllama(OllamaAddress))
		{
			IReadOnlyList<string> models = await _ModelCatalog._ListAsync(this, token);
			if(OllamaModel.Length > 0 && !models.Select(_ModelCatalog._ModelKey).Contains(_ModelCatalog._ModelKey(OllamaModel), StringComparer.OrdinalIgnoreCase))
			{
				throw new InvalidOperationException(T("model.remote.missing",
					"“$MODEL” is not installed on this Ollama server. Have its administrator install it or select an installed model.")
					.Replace("$MODEL", OllamaModel));
			}
			return;
		}

		OllamaSetup setup = new(new Uri(OllamaAddress));
		Progress<OllamaSetupProgress> progress = new(n =>
		{
			if(token.IsCancellationRequested) { return; }
			string message = n.Stage switch
			{
				OllamaSetupStage.DOWNLOADING => T("downloading", "Downloading Ollama…"),
				OllamaSetupStage.VERIFYING => T("verifying", "Verifying installer…"),
				OllamaSetupStage.INSTALLING => T("installing", "Installing Ollama…"),
				OllamaSetupStage.STARTING => T("starting", "Starting Ollama…"),
				OllamaSetupStage.WAITING_FOR_API => T("waiting_for_api", "Waiting for the Ollama API…"),
				_ => T("working", "Connecting…")
			};
			if(n.BytesReceived > 0) { message += $" ({n.BytesReceived / 1048576} MiB)"; }
			status?.Invoke(message);
		});
		OllamaConnection connection = await setup.EnsureConnectedAsync(true, progress, token);
		if(OllamaModel.Length > 0)
		{
			await _ModelCatalog._EnsureInstalledAsync(connection, OllamaModel, new Progress<string>(m => status?.Invoke(m)), token);
		}
	}


	/// <summary>Inspects this draft or loaded configuration without contacting the provider.</summary>
	/// <param name="enabled">Whether the calling application has enabled AI support.</param>
	/// <returns>Returns the effective configuration status.</returns>
	public ModelConfigurationStatus GetStatus(bool enabled)
	{
		string? model = string.IsNullOrWhiteSpace(Model) ? null : Model;
		if(Provider == ModelProvider.GITHUB_COPILOT)
		{
			return new(enabled, model == null ? ModelConfigurationIssue.MISSING_MODEL : ModelConfigurationIssue.NONE,
					   model: model, configuration: model == null ? null : _Copy(), apiType: ApiType);
		}
		Uri address;
		try { address = _EffectiveBaseAddress(); }
		catch(ArgumentException) { return new(enabled, ModelConfigurationIssue.INVALID_BASE_URL, model: model); }
		if(model == null) { return new(enabled, ModelConfigurationIssue.MISSING_MODEL, address); }

		if(!UseOllama && string.IsNullOrWhiteSpace(ApiKey))
		{
			if(_StoredApiKeyUnavailable) { return new(enabled, ModelConfigurationIssue.UNAVAILABLE_API_KEY, address, model); }
			if(_ModelTest._IsOpenAI(ApiAddress) || _ModelTest._IsAzureOpenAI(ApiAddress))
			{
				return new(enabled, ModelConfigurationIssue.MISSING_API_KEY, address, model);
			}
		}

		try { _ = _Authorization(); }
		catch(FormatException) { return new(enabled, ModelConfigurationIssue.INVALID_API_KEY, address, model); }
		return new(enabled, ModelConfigurationIssue.NONE, address, model, _Copy());
	}


	/// <summary>Sends a fixed test message to the selected model.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns true if the response contains assistant text, false for a completion without text.</returns>
	public async Task<bool> TestAsync(CancellationToken cancellationToken = default)
	{
		if(Provider != ModelProvider.GITHUB_COPILOT) { return await _ModelTest._RunAsync(this, cancellationToken).ConfigureAwait(false); }

		string? text = await _Copilot._CompleteAsync(CopilotAccount, CopilotModel, "Reply with the single word OK.", TimeSpan.FromSeconds(60),
												   cancellationToken).ConfigureAwait(false);
		return !string.IsNullOrWhiteSpace(text);
	}


	/// <summary>Sends one text prompt to GitHub Copilot using the selected model and account.</summary>
	/// <param name="prompt">Prompt to send.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the assistant's text, or NULL if no text was returned.</returns>
	public Task<string?> CompleteWithCopilotAsync(string prompt, CancellationToken cancellationToken = default)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(prompt);
		if(Provider != ModelProvider.GITHUB_COPILOT) { throw new InvalidOperationException("Select GitHub Copilot as the model provider."); }
		return _Copilot._CompleteAsync(CopilotAccount, CopilotModel, prompt, TimeSpan.FromMinutes(5), cancellationToken);
	}


	/// <summary>Creates an OpenAI-compatible client from the active profile.</summary>
	/// <returns>Returns a caller-owned client with the appropriate base address and authentication.</returns>
	/// <exception cref="ArgumentException">The endpoint is invalid.</exception>
	/// <exception cref="InvalidOperationException">The selected provider uses the Copilot SDK.</exception>
	public HttpClient CreateHttpClient()
	{
		if(Provider == ModelProvider.GITHUB_COPILOT) { throw new InvalidOperationException("GitHub Copilot uses the Copilot SDK."); }
		AuthenticationHeaderValue? authorization = _Authorization();
		HttpClient client = _CreateClient(_EffectiveBaseAddress());
		client.DefaultRequestHeaders.Authorization = authorization;
		return client;
	}


	/// <summary>Creates a chat client for the active profile.</summary>
	/// <returns>Returns a caller-owned chat client that streams responses and invokes <see cref="AIFunction"/> tools.</returns>
	/// <remarks><para>For Ollama and OpenAI-compatible providers, the client uses the Chat Completions API with server-sent events.
	///          Tools that are <see cref="AIFunction"/> instances are invoked automatically, and the conversation continues with their
	///          results; a call of a tool that is only a declaration ends the response with <see cref="ChatFinishReason.ToolCalls"/>.</para>
	///          <para>For GitHub Copilot, a Copilot session keeps the conversation and invokes the tools itself; all tools must be
	///          <see cref="AIFunction"/> instances. The runtime's built-in tools are not available.</para>
	///          <para>In both cases the updates report each tool call with <see cref="FunctionCallContent.InformationalOnly"/> set,
	///          followed by its result.</para></remarks>
	/// <exception cref="InvalidOperationException">No model is selected.</exception>
	/// <exception cref="ArgumentException">The endpoint is invalid.</exception>
	public IChatClient CreateChatClient()
	{
		if(!Enum.IsDefined(Provider)) { throw new InvalidOperationException("Select a supported model provider."); }
		if(string.IsNullOrWhiteSpace(Model)) { throw new InvalidOperationException("A model name is required."); }
		if(Provider == ModelProvider.GITHUB_COPILOT) { return new _CopilotChatClient(CopilotAccount, CopilotModel); }
		return new _OpenAiChatClient(this);
	}
}
