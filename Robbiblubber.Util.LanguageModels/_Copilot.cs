namespace Robbiblubber.Util.LanguageModels;

using Microsoft.Copilot;
using Microsoft.Copilot.Rpc;

using Microsoft.Extensions.AI;



/// <summary>Connects the configuration dialog and its model test to the bundled Copilot runtime.</summary>
internal static class _Copilot
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Returns if a name belongs to an account.</summary>
	/// <param name="account">Name of the account.</param>
	/// <param name="login">User name.</param>
	/// <param name="host">Address of the GitHub host.</param>
	/// <returns>Returns TRUE if the account has this name, otherwise returns FALSE.</returns>
	private static bool _IsAccount(string account, string? login, string? host)
	{
		return account.Equals(_AccountName(login, host), StringComparison.OrdinalIgnoreCase);
	}


	/// <summary>Creates a client that uses the current user's Copilot sign-in.</summary>
	/// <returns>Returns a caller-owned Copilot client.</returns>
	private static CopilotClient _CreateClient()
	{
		Dictionary<string, string> environment = new(OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
		foreach(System.Collections.DictionaryEntry variable in Environment.GetEnvironmentVariables())
		{
			environment[(string) variable.Key] = (string) variable.Value!;
		}
		environment.Remove("COPILOT_GITHUB_TOKEN");
		environment.Remove("GH_TOKEN");
		environment.Remove("GITHUB_TOKEN");

		return new(new CopilotClientOptions { Mode = CopilotClientMode.CodingAgent, Runtime = RuntimeConnection.ForSpawnedStdio(environment: environment) });
	}


	// Permission decisions and the browser sign-in use typed RPC APIs that the SDK marks as experimental.
#pragma warning disable MCPSDK001
	/// <summary>Creates the options for a text-only session.</summary>
	/// <param name="model">Model ID.</param>
	/// <returns>Returns the session options.</returns>
	private static CreateSessionOptions _Session(string? model)
	{
		return new()
		{
			Model = model,
			WorkingDirectory = AppContext.BaseDirectory,
			EnableConfigDiscovery = false,
			Tools = new() { AvailableTools = [] },
			Agents = new() { IncludedBuiltInAgents = [] },
			Hooks = new() { EnableRepositoryHooks = false, EnableHostHooks = false },
			Git = new() { EnableHostGitOperations = false },
			Skills = new() { Enabled = false },
			Instructions = new() { SkipCustomInstructions = true },
			GitHub = new() { TelemetryEnabled = false },
			State = new()
			{
				EnableCrossSessionStore = false,
				Memory = new() { Enabled = false },
				InfiniteSessions = new() { Enabled = false }
			},
			Permissions = new() { OnRequest = (_, _) => Task.FromResult<PermissionDecision>(new PermissionDecisionDeniedNoApprovalRuleAndCouldNotRequestFromUser()) }
		};
	}


	/// <summary>Completes the GitHub.com browser sign-in and lets the runtime store the credentials.</summary>
	/// <param name="client">Started Copilot client.</param>
	/// <param name="openBrowser">Opens the authorization page.</param>
	/// <param name="token">Cancellation token.</param>
	/// <returns>Returns the name of the account.</returns>
	/// <remarks>The runtime saves the account next to the ones it knows, without selecting it.</remarks>
	private static async Task<string> _SignInAsync(CopilotClient client, Action<Uri> openBrowser, CancellationToken token)
	{
		ServerAccountAuthenticateApi authenticate = client.Rpc.Account.Authenticate;
		AccountAuthenticateFlow flow = await authenticate.BeginAsync(new AccountAuthenticateBeginRequestGitHub { Method = AuthenticateMethod.Web }, token)
														 .ConfigureAwait(false);
		bool completed = false;
		try
		{
			while(true)
			{
				token.ThrowIfCancellationRequested();
				AccountAuthenticateStep step = await authenticate.AdvanceAsync(flow.FlowId, cancellationToken: token).ConfigureAwait(false);
				switch(step)
				{
					case AccountAuthenticateStepOpenUrl page when Uri.TryCreate(page.Url, UriKind.Absolute, out Uri? address) &&
																  address.Scheme == Uri.UriSchemeHttps && address.Host == "github.com" &&
																  address.UserInfo.Length == 0:
						openBrowser(_WithAccountPicker(address));
						break;
					case AccountAuthenticateStepCompleted done:
						completed = true;
						return _AccountName(done.Account.Login, done.Account.Host);
					case AccountAuthenticateStepPlaintextConsentRequired:
						throw new InvalidOperationException("Copilot could not store the sign-in securely. Check your system credential store.");
					case AccountAuthenticateStepFailed error when (error.Reason == AccountAuthenticateFailure.Cancelled):
						throw new OperationCanceledException(error.Message);
					case AccountAuthenticateStepFailed error:
						throw new InvalidOperationException(error.Message);
					default:
						throw new InvalidOperationException("GitHub Copilot could not finish the browser sign-in.");
				}
			}
		}
		finally
		{
			if(!completed)
			{
				using CancellationTokenSource cleanup = new(TimeSpan.FromSeconds(3));
				try { await authenticate.CancelAsync(flow.FlowId, cleanup.Token).ConfigureAwait(false); }
				catch(Exception ex) when(ex is RemoteRpcException or IOException or OperationCanceledException or InvalidOperationException) { }
			}
		}
	}
#pragma warning restore MCPSDK001



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the name that an account is shown and saved with.</summary>
	/// <param name="login">User name.</param>
	/// <param name="host">Address of the GitHub host.</param>
	/// <returns>Returns the user name, followed by the host if it is not GitHub.com.</returns>
	internal static string _AccountName(string? login, string? host)
	{
		string server = (Uri.TryCreate(host, UriKind.Absolute, out Uri? address) ? address.Host : (host ?? string.Empty));

		if(string.IsNullOrEmpty(login)) { return string.Empty; }
		return ((server.Length == 0) || server.Equals("github.com", StringComparison.OrdinalIgnoreCase)) ? login : (login + "@" + server);
	}


	/// <summary>Adds the account picker to the address of the GitHub authorization page.</summary>
	/// <param name="address">Address of the authorization page.</param>
	/// <returns>Returns the address.</returns>
	/// <remarks>Without it, GitHub uses the account that is signed in to the browser without asking.</remarks>
	internal static Uri _WithAccountPicker(Uri address)
	{
		if(address.Query.Contains("prompt=", StringComparison.Ordinal)) { return address; }
		return new UriBuilder(address) { Query = ((address.Query.Length > 1) ? (address.Query[1..] + "&") : string.Empty) + "prompt=select_account" }.Uri;
	}


	/// <summary>Creates a client that uses the current user's Copilot sign-in.</summary>
	/// <returns>Returns a caller-owned Copilot client.</returns>
	internal static CopilotClient _NewClient()
	{
		return _CreateClient();
	}


#pragma warning disable MCPSDK001
	/// <summary>Creates the session options for a chat.</summary>
	/// <param name="model">Model ID.</param>
	/// <param name="instructions">System instructions that replace the runtime's own, NULL to keep them.</param>
	/// <param name="tools">Tools the model may call; the session invokes them and allows nothing else.</param>
	/// <param name="effort">Reasoning effort that the model supports, NULL for its default.</param>
	/// <returns>Returns the session options.</returns>
	internal static CreateSessionOptions _ChatSession(string model, string? instructions, IReadOnlyList<AIFunction> tools, string? effort = null)
	{
		HashSet<string> names = tools.Select(m => m.Name).ToHashSet(StringComparer.Ordinal);
		CreateSessionOptions rval = _Session(model);

		rval.Events.Streaming = true;
		if(effort is not null) { rval.Inference.ReasoningEffort = effort; }
		if(instructions is not null) { rval.SystemMessage = new SystemMessageConfig { Mode = SystemMessageMode.Replace, Content = instructions }; }
		if(tools.Count > 0)
		{
			rval.Tools.Definitions = [.. tools];
			rval.Tools.AvailableTools = [.. names];
		}
		rval.Permissions.OnRequest = (m, _) => Task.FromResult<PermissionDecision>(((m is PermissionRequestCustomTool t) && names.Contains(t.ToolName ?? string.Empty))
			? new PermissionDecisionApproveOnce()
			: new PermissionDecisionDeniedNoApprovalRuleAndCouldNotRequestFromUser());
		return rval;
	}
#pragma warning restore MCPSDK001


#pragma warning disable MCPSDK001
	/// <summary>Finds the account that a client uses.</summary>
	/// <param name="client">Started Copilot client.</param>
	/// <param name="account">Name of the account, an empty string for the default account of the runtime.</param>
	/// <param name="token">Cancellation token.</param>
	/// <returns>Returns the account, or NULL if the client uses its default account.</returns>
	/// <exception cref="_SignInRequiredException">Thrown when the account is not signed in.</exception>
	internal static async Task<AccountAllUsers?> _FindAccountAsync(CopilotClient client, string account, CancellationToken token)
	{
		GetAuthStatusResponse status = await client.GetAuthStatusAsync(token).ConfigureAwait(false);
		if(status.IsAuthenticated && ((account.Length == 0) || _IsAccount(account, status.Login, status.Host))) { return null; }
		if(account.Length == 0) { throw new _SignInRequiredException(); }

		IList<AccountAllUsers> users = await client.Rpc.Account.GetAllUsersAsync(token).ConfigureAwait(false);
		return users.FirstOrDefault(m => _IsAccount(account, m.AuthInfo.Login, m.AuthInfo.Host)) ?? throw new _SignInRequiredException();
	}


	/// <summary>Gets the reasoning efforts that a model supports.</summary>
	/// <param name="client">Started Copilot client.</param>
	/// <param name="model">Model ID.</param>
	/// <param name="user">Account as returned by <see cref="_FindAccountAsync"/>, NULL for the default account.</param>
	/// <param name="token">Cancellation token.</param>
	/// <returns>Returns the efforts; the list is empty if the model has none or they are not known.</returns>
	internal static async Task<IReadOnlyList<string>> _GetEffortsAsync(CopilotClient client, string model, AccountAllUsers? user, CancellationToken token)
	{
		try
		{
			ModelsListRequest request = ((user is null) ? new() : new() { SelectionId = user.SelectionId });
			ModelList models = await client.Rpc.Models.ListAsync(request, token).ConfigureAwait(false);

			return (models.Models.FirstOrDefault(m => m.Id == model)?.SupportedReasoningEfforts?.ToArray() ?? []);
		}
		catch(Exception) when (!token.IsCancellationRequested) { return []; }
	}


	/// <summary>Starts a session for an account.</summary>
	/// <param name="client">Started Copilot client.</param>
	/// <param name="options">Session options.</param>
	/// <param name="user">Account as returned by <see cref="_FindAccountAsync"/>, NULL for the default account.</param>
	/// <param name="token">Cancellation token.</param>
	/// <returns>Returns a caller-owned session.</returns>
	/// <remarks>The account applies to this session only; the default account of the runtime does not change.</remarks>
	internal static Task<CopilotSession> _CreateSessionAsync(CopilotClient client, CreateSessionOptions options, AccountAllUsers? user, CancellationToken token)
	{
		if(user is not null)
		{
			if(string.IsNullOrEmpty(user.Token)) { throw new _SignInRequiredException(); }
			options.GitHub.Token = user.Token;
		}
		return client.CreateSessionAsync(options, token);
	}
#pragma warning restore MCPSDK001


	/// <summary>Uses an existing Copilot account or signs in, and lists its available models.</summary>
	/// <param name="account">Name of the account, an empty string for the default account of the runtime.</param>
	/// <param name="openBrowser">Optional browser launcher. Null to check an existing sign-in only.</param>
	/// <param name="token">Cancellation token.</param>
	/// <returns>Returns the account with its model IDs, and the names of all accounts that are signed in.</returns>
	/// <remarks>After a sign-in, the new account is used instead of <paramref name="account"/>.</remarks>
	internal static async Task<_Connection> _ConnectAsync(string account, Action<Uri>? openBrowser, CancellationToken token)
	{
		if(openBrowser != null)
		{
			using CancellationTokenSource signIn = CancellationTokenSource.CreateLinkedTokenSource(token);
			signIn.CancelAfter(TimeSpan.FromMinutes(5));
			await using CopilotClient login = _CreateClient();
			await login.StartAsync(signIn.Token).ConfigureAwait(false);
			account = await _SignInAsync(login, openBrowser, signIn.Token).ConfigureAwait(false);
		}

		// A new runtime is started after sign-in, because the running one may not know the saved account yet.
		await using CopilotClient client = _CreateClient();
		using CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
		timeout.CancelAfter(TimeSpan.FromSeconds(20));
		await client.StartAsync(timeout.Token).ConfigureAwait(false);

#pragma warning disable MCPSDK001
		GetAuthStatusResponse status = await client.GetAuthStatusAsync(timeout.Token).ConfigureAwait(false);
		IList<AccountAllUsers> users = await client.Rpc.Account.GetAllUsersAsync(timeout.Token).ConfigureAwait(false);
		string current = (status.IsAuthenticated ? _AccountName(status.Login, status.Host) : string.Empty);
		string[] accounts = users.Select(m => _AccountName(m.AuthInfo.Login, m.AuthInfo.Host)).Append(current).Where(m => m.Length > 0)
								 .Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase).ToArray();

		AccountAllUsers? user;
		try { user = await _FindAccountAsync(client, account, timeout.Token).ConfigureAwait(false); }
		catch(_SignInRequiredException) { return new(null, [], accounts); }

		string name = ((user is null) ? current : _AccountName(user.AuthInfo.Login, user.AuthInfo.Host));
		try
		{
			IEnumerable<string> models = ((user is null) ?
				(await client.ListModelsAsync(timeout.Token).ConfigureAwait(false)).Select(m => m.Id) :
				(await client.Rpc.Models.ListAsync(new ModelsListRequest { SelectionId = user.SelectionId }, timeout.Token).ConfigureAwait(false)).Models.Select(m => m.Id));
			return new(name, models.Distinct(StringComparer.Ordinal).ToArray(), accounts);
		}
		catch(RemoteRpcException ex) { return new(name, [], accounts, ex.Message); }
#pragma warning restore MCPSDK001
	}


	/// <summary>Sends a message to the selected Copilot model in a text-only session.</summary>
	/// <param name="account">Name of the account, an empty string for the default account of the runtime.</param>
	/// <param name="model">Selected Copilot model ID.</param>
	/// <param name="prompt">Text to send to the model.</param>
	/// <param name="duration">Time allowed to finish the request.</param>
	/// <param name="token">Cancellation token.</param>
	/// <returns>Returns the assistant's text, or NULL if no text was returned.</returns>
	internal static async Task<string?> _CompleteAsync(string account, string model, string prompt, TimeSpan duration, CancellationToken token)
	{
		if(string.IsNullOrWhiteSpace(model)) { throw new InvalidOperationException("A model name is required."); }
		using CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
		timeout.CancelAfter(duration);
		await using CopilotClient client = _CreateClient();
		await client.StartAsync(timeout.Token).ConfigureAwait(false);
#pragma warning disable MCPSDK001
		AccountAllUsers? user = await _FindAccountAsync(client, account, timeout.Token).ConfigureAwait(false);
#pragma warning restore MCPSDK001
		await using CopilotSession session = await _CreateSessionAsync(client, _Session(model), user, timeout.Token).ConfigureAwait(false);
		string? error = null;
		using IDisposable subscription = session.On<SessionErrorEvent>(e => error = e.Data.Message);
		AssistantMessageEvent? answer = await session.SendAndWaitAsync(new MessageOptions { Prompt = prompt }, duration, cancellationToken: timeout.Token)
													 .ConfigureAwait(false);
		if(!string.IsNullOrWhiteSpace(error)) { throw new InvalidOperationException(error); }
		return answer?.Data.Content;
	}



	/// <summary>This class describes the account that is used and the other ones that are signed in.</summary>
	/// <param name="_Login">Name of the account, NULL if sign-in is required, an empty string if the name is unknown.</param>
	/// <param name="_Models">Model IDs that are available to the account.</param>
	/// <param name="_Accounts">Names of all accounts that are signed in.</param>
	/// <param name="_Error">Reason why the models of the account could not be loaded, NULL if they were. Another account can still be selected.</param>
	internal sealed record class _Connection(string? _Login, string[] _Models, string[] _Accounts, string? _Error = null);



	/// <summary>Indicates that Copilot requires an interactive sign-in.</summary>
	internal sealed class _SignInRequiredException: InvalidOperationException
	{
		/// <summary>Creates a sign-in error for a model test.</summary>
		internal _SignInRequiredException(): base("Sign in with GitHub to use Copilot.") { }
	}
}
