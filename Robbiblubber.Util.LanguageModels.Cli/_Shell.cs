namespace Robbiblubber.Util.LanguageModels.Cli;

using System.Reflection;
using System.Security.Cryptography;

using Robbiblubber.Util.LocalOllama;



/// <summary>This class implements the llmcfg commands.</summary>
/// <remarks>The settings scope is the shared file (default), the file of a tool (<c>--tool</c>, see <see cref="ModelConfiguration.GetToolFile"/>)
/// or any application file (<c>--file</c>). Tools and application files fall back to the shared settings while they do not exist.</remarks>
internal sealed class _Shell
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Environment variable with the password of protected settings.</summary>
	private const string _PASSWORD_VARIABLE = "LLMCFG_PASSWORD";

	/// <summary>Command syntax.</summary>
	private const string _USAGE = """
		Usage: llmcfg [--tool|-t <TOOL> | --file|-f <FILE>] <command> [options]

		Configures the language model used by robbiblubber.org applications. Without --tool or --file the
		shared settings are used, which apply to all tools. --tool <TOOL> configures one tool (e.g. docw);
		a tool without own settings uses the shared settings. --file selects an application settings file.

		Commands:
		  show                     Shows the settings and their status (default).
		  set [options]            Changes the settings:
		      --provider|-p <P>      ollama, openai (OpenAI-compatible API) or copilot (GitHub Copilot).
		      --address|-a <URL>     Ollama server or API base address of the provider.
		      --account <USER>       GitHub user name of the Copilot account ("" for the default account).
		      --model|-m <MODEL>     Model ID.
		      --key|-k <KEY>         API key; "-" reads it from the terminal or the standard input.
		      --no-key               Removes the API key.
		      --password             Protects the file with a new password (asked twice).
		      --no-password          Removes the password protection.
		  models                   Lists the models of the provider (* marks the selected one).
		  accounts                 Lists the GitHub Copilot accounts that are signed in (* marks the one that is used).
		  signin                   Signs in to GitHub Copilot in the browser. Further accounts can be added.
		  prepare                  Installs and starts a local Ollama and downloads the model.
		  test                     Sends a test message to the model.
		  password [--remove]      Sets, changes or removes the password of the file.
		  reset [--yes|-y]         Deletes the settings file (a tool then uses the shared settings;
		                           the shared file needs --yes).
		  path                     Prints the settings file.
		  help                     Shows this text.

		Protected files ask for the password, or read it from LLMCFG_PASSWORD.
		Exit codes: 0 success, 1 settings not usable or test failed, 2 error.
		""";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Output.</summary>
	private readonly TextWriter _Out;

	/// <summary>Error output.</summary>
	private readonly TextWriter _Error;

	/// <summary>Input for secrets.</summary>
	private readonly _IInput _Input;

	/// <summary>Shared settings file.</summary>
	private readonly string _SharedFile;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="output">Output.</param>
	/// <param name="error">Error output.</param>
	/// <param name="input">Input for secrets.</param>
	/// <param name="sharedFile">Shared settings file, NULL for the file of the current user (other files are used by tests).</param>
	internal _Shell(TextWriter output, TextWriter error, _IInput input, string? sharedFile = null)
	{
		_Out = output;
		_Error = error;
		_Input = input;
		_SharedFile = sharedFile ?? ModelConfiguration._SharedFile;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Returns the display name of a provider.</summary>
	/// <param name="provider">Provider.</param>
	/// <returns>Returns the name.</returns>
	private static string _ProviderName(ModelProvider provider)
	{
		return provider switch
		{
			ModelProvider.OLLAMA         => "Ollama",
			ModelProvider.GITHUB_COPILOT => "GitHub Copilot",
			_                            => "OpenAI-compatible API"
		};
	}


	/// <summary>Parses a provider name.</summary>
	/// <param name="text">Provider name.</param>
	/// <returns>Returns the provider.</returns>
	/// <exception cref="_UsageException">Thrown when the name is unknown.</exception>
	private static ModelProvider _ParseProvider(string text)
	{
		switch(text.Trim().ToLowerInvariant())
		{
			case "ollama":                                                   return ModelProvider.OLLAMA;
			case "openai": case "openai-compatible": case "api":             return ModelProvider.OPENAI_COMPATIBLE;
			case "copilot": case "github-copilot": case "github":            return ModelProvider.GITHUB_COPILOT;
			default: throw new _UsageException($"Unknown provider \"{text}\". Use ollama, openai or copilot.");
		}
	}


	/// <summary>Returns the text for a configuration issue.</summary>
	/// <param name="issue">Issue.</param>
	/// <returns>Returns the text.</returns>
	private static string _IssueText(ModelConfigurationIssue issue)
	{
		return issue switch
		{
			ModelConfigurationIssue.NONE                => "ready",
			ModelConfigurationIssue.MISSING_FILE        => "not configured",
			ModelConfigurationIssue.LOCKED              => "locked (password required)",
			ModelConfigurationIssue.UNREADABLE_FILE     => "the file cannot be read",
			ModelConfigurationIssue.INVALID_BASE_URL    => "the address is invalid",
			ModelConfigurationIssue.MISSING_MODEL       => "no model selected",
			ModelConfigurationIssue.MISSING_API_KEY     => "the provider needs an API key",
			ModelConfigurationIssue.UNAVAILABLE_API_KEY => "the stored API key cannot be read here (it was saved for another Windows user)",
			ModelConfigurationIssue.INVALID_API_KEY     => "the API key is invalid",
			_                                           => issue.ToString()
		};
	}


	/// <summary>Masks an API key.</summary>
	/// <param name="key">API key.</param>
	/// <returns>Returns the masked key, "-" if there is none.</returns>
	private static string _Mask(string key)
	{
		if(string.IsNullOrEmpty(key)) { return "-"; }
		return ((key.Length <= 8) ? "set" : ("set (…" + key[^4..] + ")"));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Determines the settings file of the command line.</summary>
	/// <param name="args">Arguments.</param>
	/// <returns>Returns the file, a flag for the shared file and a label for messages.</returns>
	/// <exception cref="_UsageException">Thrown when --tool and --file are both given.</exception>
	private (string Path, bool Shared, string Label) _Scope(_Arguments args)
	{
		string? tool = args.Get("tool");
		string? file = args.Get("file");

		if((tool is not null) && (file is not null)) { throw new _UsageException("Use either --tool or --file."); }
		if(tool is not null)
		{
			try { return (ModelConfiguration.GetToolFile(tool), false, "tool " + tool.ToLowerInvariant()); }
			catch(ArgumentException ex) { throw new _UsageException(ex.Message); }
		}
		if(file is not null) { return (Path.GetFullPath(file), false, "file " + Path.GetFileName(file)); }
		return (_SharedFile, true, "shared settings");
	}


	/// <summary>Gets the password of a protected file from the environment or the user.</summary>
	/// <param name="path">File.</param>
	/// <returns>Returns the password.</returns>
	/// <exception cref="_UsageException">Thrown when no password is available.</exception>
	private string _Password(string path)
	{
		string? rval = Environment.GetEnvironmentVariable(_PASSWORD_VARIABLE);

		if(!string.IsNullOrEmpty(rval)) { return rval; }
		if(!_Input.IsInteractive) { throw new _UsageException($"{path} is password-protected. Set {_PASSWORD_VARIABLE}."); }
		rval = _Input.ReadSecret($"Password for {path}: ");
		if(string.IsNullOrEmpty(rval)) { throw new OperationCanceledException(); }
		return rval;
	}


	/// <summary>Asks for a new password twice.</summary>
	/// <returns>Returns the password.</returns>
	/// <exception cref="_UsageException">Thrown when the input is not a terminal or the entries differ.</exception>
	private string _NewPassword()
	{
		string? rval = Environment.GetEnvironmentVariable(_PASSWORD_VARIABLE + "_NEW");

		if(!string.IsNullOrEmpty(rval)) { return rval; }
		if(!_Input.IsInteractive) { throw new _UsageException($"Set {_PASSWORD_VARIABLE}_NEW to set a password without a terminal."); }
		rval = _Input.ReadSecret("New password: ");
		if(string.IsNullOrEmpty(rval)) { throw new OperationCanceledException(); }
		if(_Input.ReadSecret("Repeat the password: ") != rval) { throw new _UsageException("The passwords do not match."); }
		return rval;
	}


	/// <summary>Reads a settings file.</summary>
	/// <param name="file">File.</param>
	/// <param name="password">Returns the password, NULL if the file is not protected.</param>
	/// <returns>Returns the configuration, defaults if the file does not exist.</returns>
	private ModelConfiguration _Read(ModelConfigurationFile file, out string? password)
	{
		password = (file.IsPasswordProtected ? _Password(file.Path) : null);
		return file.Read(password);
	}


	/// <summary>Loads the effective configuration: the selected file, or the shared settings if it does not exist.</summary>
	/// <param name="args">Arguments.</param>
	/// <returns>Returns the configuration and the file it was read from, NULL if no file exists.</returns>
	private (ModelConfiguration Configuration, string? Source) _Effective(_Arguments args)
	{
		(string path, bool shared, _) = _Scope(args);
		ModelConfigurationFile file = new(path, false);

		if(!file.Exists && !shared) { file = new(_SharedFile, false); }
		return (_Read(file, out _), (file.Exists ? file.Path : null));
	}


	/// <summary>Saves a configuration.</summary>
	/// <param name="file">File.</param>
	/// <param name="configuration">Configuration.</param>
	/// <param name="password">Password, NULL to save without protection.</param>
	/// <exception cref="_UsageException">Thrown when an API key cannot be stored without password on this system.</exception>
	private static void _Save(ModelConfigurationFile file, ModelConfiguration configuration, string? password)
	{
		try { file.Save(configuration, password); }
		catch(PlatformNotSupportedException)
		{
			throw new _UsageException("An API key can only be stored with a password on this system. Add --password.");
		}
	}


	/// <summary>Writes the settings of a configuration.</summary>
	/// <param name="configuration">Configuration.</param>
	/// <returns>Returns the status.</returns>
	private ModelConfigurationStatus _Write(ModelConfiguration configuration)
	{
		ModelConfigurationStatus rval = configuration.GetStatus(true);

		_Out.WriteLine($"Provider  {_ProviderName(configuration.Provider)}");
		if(configuration.Provider == ModelProvider.OLLAMA) { _Out.WriteLine($"Address   {configuration.OllamaAddress}"); }
		else if(configuration.Provider == ModelProvider.OPENAI_COMPATIBLE) { _Out.WriteLine($"Address   {configuration.ApiAddress}"); }
		if(configuration.Provider == ModelProvider.GITHUB_COPILOT) { _Out.WriteLine($"Account   {((configuration.CopilotAccount.Length == 0) ? "default" : configuration.CopilotAccount)}"); }
		_Out.WriteLine($"Model     {((configuration.Model.Length == 0) ? "-" : configuration.Model)}");
		if(configuration.Provider == ModelProvider.OPENAI_COMPATIBLE) { _Out.WriteLine($"API key   {_Mask(configuration.ApiKey)}"); }
		_Out.WriteLine($"Status    {_IssueText(rval.Issue)}");
		return rval;
	}


	/// <summary>Shows the settings.</summary>
	/// <param name="args">Arguments.</param>
	/// <returns>Returns the exit code.</returns>
	private int _Show(_Arguments args)
	{
		(string path, bool shared, _) = _Scope(args);
		ModelConfigurationFile file = new(path, false);
		ModelConfigurationFile? fallback = ((file.Exists || shared) ? null : new ModelConfigurationFile(_SharedFile, false));
		ModelConfigurationFile source = fallback ?? file;

		args.Allow("tool", "file");
		_Out.WriteLine($"File      {path}{(file.Exists ? (file.IsPasswordProtected ? " (password-protected)" : string.Empty) : " (not present)")}");
		if(fallback is not null)
		{
			_Out.WriteLine($"Uses      shared settings {fallback.Path}{(fallback.Exists ? string.Empty : " (not present)")}");
		}
		if(!source.Exists)
		{
			_Out.WriteLine($"Status    {_IssueText(ModelConfigurationIssue.MISSING_FILE)} (llmcfg{(shared ? string.Empty : (" " + _ScopeOption(args)))} set ...)");
			return 1;
		}
		return (_Write(_Read(source, out _)).IsConfigured ? 0 : 1);
	}


	/// <summary>Returns the scope option of the command line for hints.</summary>
	/// <param name="args">Arguments.</param>
	/// <returns>Returns the option, empty for the shared settings.</returns>
	private static string _ScopeOption(_Arguments args)
	{
		if(args.Get("tool") is string tool) { return "--tool " + tool; }
		if(args.Get("file") is string file) { return "--file \"" + file + "\""; }
		return string.Empty;
	}


	/// <summary>Changes the settings.</summary>
	/// <param name="args">Arguments.</param>
	/// <returns>Returns the exit code.</returns>
	private int _Set(_Arguments args)
	{
		(string path, bool shared, string label) = _Scope(args);
		ModelConfigurationFile file = new(path, false);
		ModelConfigurationFile? fallback = ((file.Exists || shared) ? null : new ModelConfigurationFile(_SharedFile, false));
		ModelConfiguration configuration;
		string? password;
		string? key = args.Get("key");

		args.Allow("tool", "file", "provider", "address", "account", "model", "key", "no-key", "password", "no-password");
		if(!args.Names.Any(m => (m != "tool") && (m != "file"))) { throw new _UsageException("Give at least one setting, e.g. --provider, --model or --key."); }
		if((key is not null) && args.Has("no-key")) { throw new _UsageException("Use either --key or --no-key."); }
		if(args.Has("password") && args.Has("no-password")) { throw new _UsageException("Use either --password or --no-password."); }

		configuration = _Read(file, out password);
		if((fallback is not null) && fallback.Exists) { configuration = _Read(fallback, out _); }

		if(args.Get("provider") is string provider) { configuration.Provider = _ParseProvider(provider); }
		if(args.Get("address") is string address)
		{
			switch(configuration.Provider)
			{
				case ModelProvider.OLLAMA:         configuration.OllamaAddress = address.Trim(); break;
				case ModelProvider.GITHUB_COPILOT: throw new _UsageException("GitHub Copilot has no address.");
				default:                           configuration.ApiAddress = address.Trim(); break;
			}
		}
		if(args.Get("account") is string account)
		{
			if(configuration.Provider != ModelProvider.GITHUB_COPILOT) { throw new _UsageException("Only GitHub Copilot has accounts."); }
			configuration.CopilotAccount = account.Trim();
		}
		if(args.Get("model") is string model)
		{
			switch(configuration.Provider)
			{
				case ModelProvider.OLLAMA:         configuration.OllamaModel = model.Trim(); break;
				case ModelProvider.GITHUB_COPILOT: configuration.CopilotModel = model.Trim(); break;
				default:                           configuration.ApiModel = model.Trim(); break;
			}
		}
		if(key == "-")
		{
			key = (_Input.IsInteractive ? _Input.ReadSecret("API key: ") : _Input.ReadLine());
			if(key is null) { throw new OperationCanceledException(); }
		}
		if(key is not null) { configuration.ApiKey = key.Trim(); }
		if(args.Has("no-key")) { configuration.ApiKey = string.Empty; }

		if(args.Has("password")) { password = _NewPassword(); }
		if(args.Has("no-password")) { password = null; }

		_Save(file, configuration, password);
		_Out.WriteLine($"Saved the {label}: {path}{((password is null) ? string.Empty : " (password-protected)")}");
		return (_Write(configuration).IsConfigured ? 0 : 1);
	}


	/// <summary>Sets, changes or removes the password of a settings file.</summary>
	/// <param name="args">Arguments.</param>
	/// <returns>Returns the exit code.</returns>
	private int _PasswordCommand(_Arguments args)
	{
		(string path, bool shared, _) = _Scope(args);
		ModelConfigurationFile file = new(path, false);
		ModelConfiguration configuration;
		string? password;

		args.Allow("tool", "file", "remove");
		if(!file.Exists) { throw new _UsageException($"{path} does not exist. Create it with llmcfg set first."); }
		configuration = _Read(file, out password);

		if(args.Has("remove"))
		{
			if(password is null) { _Out.WriteLine("The file has no password."); return 0; }
			_Save(file, configuration, null);
			_Out.WriteLine($"Removed the password of {path}.");
			return 0;
		}
		_Save(file, configuration, _NewPassword());
		_Out.WriteLine($"{((password is null) ? "Set" : "Changed")} the password of {path}.");
		return 0;
	}


	/// <summary>Deletes a settings file.</summary>
	/// <param name="args">Arguments.</param>
	/// <returns>Returns the exit code.</returns>
	private int _Reset(_Arguments args)
	{
		(string path, bool shared, string label) = _Scope(args);

		args.Allow("tool", "file", "yes");
		if(!File.Exists(path)) { _Out.WriteLine($"There are no settings for the {label}."); return 0; }
		if(shared && !args.Has("yes")) { throw new _UsageException("This deletes the shared settings of all tools. Add --yes to confirm."); }

		File.Delete(path);
		_Out.WriteLine($"Deleted {path}." + (shared ? string.Empty : " The shared settings apply now."));
		return 0;
	}


	/// <summary>Lists the models of the provider.</summary>
	/// <param name="args">Arguments.</param>
	/// <param name="token">Cancellation token.</param>
	/// <returns>Returns the exit code.</returns>
	private async Task<int> _Models(_Arguments args, CancellationToken token)
	{
		(ModelConfiguration configuration, _) = _Effective(args);
		IReadOnlyList<string> models;
		HashSet<string> installed = new(StringComparer.OrdinalIgnoreCase);
		string selected = _ModelCatalog._ModelKey(configuration.Model);

		args.Allow("tool", "file");
		switch(configuration.Provider)
		{
			case ModelProvider.GITHUB_COPILOT:
				_Copilot._Connection account = await _Copilot._ConnectAsync(configuration.CopilotAccount, null, token);
				if(account._Login is null) { return _NotSignedIn(configuration.CopilotAccount); }
				if(account._Login.Length > 0) { _Out.WriteLine($"Signed in as {account._Login}."); }
				if(account._Error is not null) { _Error.WriteLine($"The models could not be loaded: {account._Error}"); return 1; }
				models = account._Models;
				break;
			case ModelProvider.OLLAMA when ModelConfiguration._IsLocalOllama(configuration.OllamaAddress):
				OllamaConnection? connection = await new OllamaSetup(new Uri(configuration.OllamaAddress)).TryConnectAsync(token);
				if(connection is null)
				{
					_Error.WriteLine($"Ollama does not answer at {configuration.OllamaAddress}. Run llmcfg prepare to install and start it.");
					return 1;
				}
				installed.UnionWith(connection.Models.Select(_ModelCatalog._ModelKey));
				models = _ModelCatalog._Choices(connection.Models, await _ModelCatalog._RecommendationsAsync(connection, token));
				break;
			default:
				models = await _ModelCatalog._ListAsync(configuration, token);
				break;
		}

		foreach(string i in models)
		{
			string key = _ModelCatalog._ModelKey(i);
			_Out.WriteLine(((key == selected) ? "* " : "  ") + i + (((installed.Count > 0) && !installed.Contains(key)) ? "  (download)" : string.Empty));
		}
		if(models.Count == 0) { _Out.WriteLine("The provider lists no models."); }
		return 0;
	}


	/// <summary>Reports that an account is not signed in.</summary>
	/// <param name="account">Name of the account, an empty string for the default account.</param>
	/// <returns>Returns the exit code.</returns>
	private int _NotSignedIn(string account)
	{
		_Error.WriteLine((account.Length == 0) ? "Not signed in to GitHub Copilot. Run llmcfg signin." :
												 $"The account {account} is not signed in to GitHub Copilot. Run llmcfg signin, or select one of llmcfg accounts.");
		return 1;
	}


	/// <summary>Lists the GitHub Copilot accounts.</summary>
	/// <param name="args">Arguments.</param>
	/// <param name="token">Cancellation token.</param>
	/// <returns>Returns the exit code.</returns>
	private async Task<int> _Accounts(_Arguments args, CancellationToken token)
	{
		(ModelConfiguration configuration, _) = _Effective(args);
		_Copilot._Connection connection;

		args.Allow("tool", "file");
		connection = await _Copilot._ConnectAsync(configuration.CopilotAccount, null, token);
		foreach(string i in connection._Accounts)
		{
			_Out.WriteLine((i.Equals(connection._Login, StringComparison.OrdinalIgnoreCase) ? "* " : "  ") + i);
		}
		return ((connection._Login is null) ? _NotSignedIn(configuration.CopilotAccount) : 0);
	}


	/// <summary>Signs in to GitHub Copilot.</summary>
	/// <param name="args">Arguments.</param>
	/// <param name="token">Cancellation token.</param>
	/// <returns>Returns the exit code.</returns>
	private async Task<int> _SignIn(_Arguments args, CancellationToken token)
	{
		_Copilot._Connection account;

		args.Allow("tool", "file");
		account = await _Copilot._ConnectAsync(string.Empty, m =>
		{
			_Out.WriteLine($"Open this page to sign in: {m.AbsoluteUri}");
			_Input.OpenBrowser(m);
		}, token);

		if(account._Login is null) { _Error.WriteLine("The sign-in was not completed."); return 1; }
		_Out.WriteLine((account._Login.Length > 0) ? $"Signed in to GitHub Copilot as {account._Login}." : "Signed in to GitHub Copilot.");
		if((account._Accounts.Length > 1) && (account._Login.Length > 0))
		{
			_Out.WriteLine($"To use this account: llmcfg {((_ScopeOption(args).Length > 0) ? (_ScopeOption(args) + " ") : string.Empty)}set --provider copilot --account {account._Login}");
		}
		return 0;
	}


	/// <summary>Prepares a local Ollama.</summary>
	/// <param name="args">Arguments.</param>
	/// <param name="token">Cancellation token.</param>
	/// <returns>Returns the exit code.</returns>
	private async Task<int> _Prepare(_Arguments args, CancellationToken token)
	{
		(ModelConfiguration configuration, _) = _Effective(args);
		string last = string.Empty;

		args.Allow("tool", "file");
		if(configuration.Provider != ModelProvider.OLLAMA) { _Out.WriteLine($"Nothing to prepare for {_ProviderName(configuration.Provider)}."); return 0; }

		await configuration.PrepareAsync(m =>
		{
			if(m == last) { return; }
			last = m;
			_Out.WriteLine(m);
		}, null, token);
		_Out.WriteLine((configuration.OllamaModel.Length > 0) ? $"Ollama is ready with {configuration.OllamaModel}." : "Ollama is ready. Select a model with llmcfg set --model.");
		return 0;
	}


	/// <summary>Tests the model.</summary>
	/// <param name="args">Arguments.</param>
	/// <param name="token">Cancellation token.</param>
	/// <returns>Returns the exit code.</returns>
	private async Task<int> _Test(_Arguments args, CancellationToken token)
	{
		(ModelConfiguration configuration, string? source) = _Effective(args);
		ModelConfigurationStatus status = configuration.GetStatus(true);

		args.Allow("tool", "file");
		if(source is null) { _Error.WriteLine("No settings. Configure them with llmcfg set."); return 1; }
		if(!status.IsConfigured) { _Error.WriteLine($"The settings are not usable: {_IssueText(status.Issue)}."); return 1; }

		_Out.WriteLine($"Testing {configuration.Model} ({_ProviderName(configuration.Provider)}) from {source} ...");
		if(await configuration.TestAsync(token)) { _Out.WriteLine("The model answered."); return 0; }
		_Error.WriteLine("The model returned no text.");
		return 1;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Runs a command line.</summary>
	/// <param name="args">Command line arguments.</param>
	/// <param name="token">Cancellation token.</param>
	/// <returns>Returns the exit code.</returns>
	internal async Task<int> RunAsync(IReadOnlyList<string> args, CancellationToken token = default)
	{
		_Arguments a;

		try
		{
			a = new _Arguments(args);
			if(a.Has("help") || (a.Command == "help")) { _Out.Write(_USAGE); return 0; }
			if(a.Has("version"))
			{
				_Out.WriteLine("llmcfg " + typeof(_Shell).Assembly.GetCustomAttribute<AssemblyFileVersionAttribute>()?.Version);
				return 0;
			}
			if(a.Positional.Count > 0) { throw new _UsageException($"Unexpected argument \"{a.Positional[0]}\"."); }

			switch(a.Command ?? "show")
			{
				case "show":     return _Show(a);
				case "set":      return _Set(a);
				case "password": return _PasswordCommand(a);
				case "reset":    return _Reset(a);
				case "path":     a.Allow("tool", "file"); _Out.WriteLine(_Scope(a).Path); return 0;
				case "models":   return await _Models(a, token);
				case "accounts": return await _Accounts(a, token);
				case "signin":   return await _SignIn(a, token);
				case "prepare":  return await _Prepare(a, token);
				case "test":     return await _Test(a, token);
				default:         throw new _UsageException($"Unknown command \"{a.Command}\". Run llmcfg help.");
			}
		}
		catch(_UsageException ex) { _Error.WriteLine("error: " + ex.Message); }
		catch(OperationCanceledException) { _Error.WriteLine("Cancelled."); }
		catch(CryptographicException) { _Error.WriteLine("error: The password is wrong or the file is damaged."); }
		catch(Exception ex) when(ex is InvalidOperationException or ArgumentException or IOException or HttpRequestException or
										 InvalidDataException or UnauthorizedAccessException or FormatException or NotSupportedException)
		{
			_Error.WriteLine("error: " + ex.Message);
		}
		return 2;
	}
}
