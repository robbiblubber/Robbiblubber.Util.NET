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
	/// <returns>Returns a task that completes after sign-in.</returns>
	/// <remarks>The runtime saves the account without selecting it; a client started afterwards picks it up.</remarks>
	private static async Task _SignInAsync(CopilotClient client, Action<Uri> openBrowser, CancellationToken token)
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
						openBrowser(address);
						break;
					case AccountAuthenticateStepCompleted:
						completed = true;
						return;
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
	/// <returns>Returns the session options.</returns>
	internal static CreateSessionOptions _ChatSession(string model, string? instructions, IReadOnlyList<AIFunction> tools)
	{
		HashSet<string> names = tools.Select(m => m.Name).ToHashSet(StringComparer.Ordinal);
		CreateSessionOptions rval = _Session(model);

		rval.Events.Streaming = true;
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


	/// <summary>Uses the existing Copilot account or signs in and lists its available models.</summary>
	/// <param name="openBrowser">Optional browser launcher. Null to check an existing sign-in only.</param>
	/// <param name="token">Cancellation token.</param>
	/// <returns>Returns the signed-in account and model IDs, or null if sign-in is required.</returns>
	internal static async Task<(string _Login, string[] _Models)?> _ConnectAsync(Action<Uri>? openBrowser, CancellationToken token)
	{
		if(openBrowser != null)
		{
			using CancellationTokenSource signIn = CancellationTokenSource.CreateLinkedTokenSource(token);
			signIn.CancelAfter(TimeSpan.FromMinutes(5));
			await using CopilotClient login = _CreateClient();
			await login.StartAsync(signIn.Token).ConfigureAwait(false);
			await _SignInAsync(login, openBrowser, signIn.Token).ConfigureAwait(false);
		}

		// A new runtime is started after sign-in, because the running one does not select the saved account.
		await using CopilotClient client = _CreateClient();
		using CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
		timeout.CancelAfter(TimeSpan.FromSeconds(20));
		await client.StartAsync(timeout.Token).ConfigureAwait(false);
		GetAuthStatusResponse account = await client.GetAuthStatusAsync(timeout.Token).ConfigureAwait(false);
		if(!account.IsAuthenticated) { return null; }
		IList<Model> models = await client.ListModelsAsync(timeout.Token).ConfigureAwait(false);
		return (account.Login ?? string.Empty, models.Select(model => model.Id).Distinct(StringComparer.Ordinal).ToArray());
	}


	/// <summary>Sends a message to the selected Copilot model in a text-only session.</summary>
	/// <param name="model">Selected Copilot model ID.</param>
	/// <param name="prompt">Text to send to the model.</param>
	/// <param name="duration">Time allowed to finish the request.</param>
	/// <param name="token">Cancellation token.</param>
	/// <returns>Returns the assistant's text, or NULL if no text was returned.</returns>
	internal static async Task<string?> _CompleteAsync(string model, string prompt, TimeSpan duration, CancellationToken token)
	{
		if(string.IsNullOrWhiteSpace(model)) { throw new InvalidOperationException("A model name is required."); }
		using CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
		timeout.CancelAfter(duration);
		await using CopilotClient client = _CreateClient();
		await client.StartAsync(timeout.Token).ConfigureAwait(false);
		if(!(await client.GetAuthStatusAsync(timeout.Token).ConfigureAwait(false)).IsAuthenticated)
		{
			throw new _SignInRequiredException();
		}
		await using CopilotSession session = await client.CreateSessionAsync(_Session(model), timeout.Token).ConfigureAwait(false);
		string? error = null;
		using IDisposable subscription = session.On<SessionErrorEvent>(e => error = e.Data.Message);
		AssistantMessageEvent? answer = await session.SendAndWaitAsync(new MessageOptions { Prompt = prompt }, duration, cancellationToken: timeout.Token)
													 .ConfigureAwait(false);
		if(!string.IsNullOrWhiteSpace(error)) { throw new InvalidOperationException(error); }
		return answer?.Data.Content;
	}



	/// <summary>Indicates that Copilot requires an interactive sign-in.</summary>
	internal sealed class _SignInRequiredException: InvalidOperationException
	{
		/// <summary>Creates a sign-in error for a model test.</summary>
		internal _SignInRequiredException(): base("Sign in with GitHub to use Copilot.") { }
	}
}
