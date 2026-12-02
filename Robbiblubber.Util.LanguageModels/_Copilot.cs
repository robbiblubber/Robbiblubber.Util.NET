namespace Robbiblubber.Util.LanguageModels;

using GitHub.Copilot;
using GitHub.Copilot.Rpc;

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

		return new(new CopilotClientOptions { Connection = RuntimeConnection.ForStdio(), Environment = environment });
	}


	// Permission denials and browser sign-in use typed RPC APIs from the pinned SDK.
#pragma warning disable GHCP001
	/// <summary>Creates a session for sign-in or a fixed text-only model test.</summary>
	/// <param name="model">Model ID for the test, or null for sign-in.</param>
	/// <returns>Returns the session options.</returns>
	private static SessionConfig _Session(string? model)
	{
		return new()
		{
			Model = model,
			WorkingDirectory = AppContext.BaseDirectory,
			AvailableTools = [],
			IncludedBuiltInAgents = [],
			EnableConfigDiscovery = false,
			EnableFileHooks = false,
			EnableHostGitOperations = false,
			EnableSkills = false,
			EnableSessionStore = false,
			EnableSessionTelemetry = false,
			SkipCustomInstructions = true,
			Memory = new() { Enabled = false },
			InfiniteSessions = new() { Enabled = false },
			OnPermissionRequest = (_, _) => Task.FromResult<PermissionDecision>(new PermissionDecisionDeniedNoApprovalRuleAndCouldNotRequestFromUser())
		};
	}


	/// <summary>Completes the GitHub.com browser sign-in and lets the runtime store the credentials.</summary>
	/// <param name="client">Started Copilot client.</param>
	/// <param name="openBrowser">Opens the authorization page.</param>
	/// <param name="token">Cancellation token.</param>
	/// <returns>Returns a task that completes after sign-in.</returns>
	private static async Task _SignInAsync(CopilotClient client, Action<Uri> openBrowser, CancellationToken token)
	{
		await using CopilotSession session = await client.CreateSessionAsync(_Session(null), token).ConfigureAwait(false);
		AccountsLoginApi login = session.Rpc.Accounts.Login;
		AuthLoginBegun flow = await login.BeginAsync(LoginProviderKind.GitHubDotCom, token).ConfigureAwait(false);
		bool completed = false;
		try
		{
			AuthLoginStep step = flow.Step;
			while(true)
			{
				token.ThrowIfCancellationRequested();
				switch(step)
				{
					case AuthLoginStepOpenUrl page when Uri.TryCreate(page.Url, UriKind.Absolute, out Uri? address) &&
														 address.Scheme == Uri.UriSchemeHttps && address.Host == "github.com" &&
														 address.UserInfo.Length == 0:
						openBrowser(address);
						break;
					case AuthLoginStepAwaiting:
					case AuthLoginStepNeedsInteraction:
						break;
					case AuthLoginStepCompleted result when result.Result.Status == AuthLoginResultStatus.Completed:
						completed = true;
						return;
					case AuthLoginStepCompleted result when result.Result.Status == AuthLoginResultStatus.NeedsPlaintextConsent:
						throw new InvalidOperationException("Copilot could not store the sign-in securely. Check your system credential store.");
					case AuthLoginStepError error:
						throw new InvalidOperationException(error.Message);
					default:
						throw new InvalidOperationException("GitHub Copilot could not finish the browser sign-in.");
				}
				step = await login.AdvanceAsync(flow.FlowId, cancellationToken: token).ConfigureAwait(false);
			}
		}
		finally
		{
			if(!completed)
			{
				using CancellationTokenSource cleanup = new(TimeSpan.FromSeconds(3));
				try { await login.CancelAsync(flow.FlowId, cleanup.Token).ConfigureAwait(false); }
				catch(Exception ex) when(ex is RemoteRpcException or IOException or OperationCanceledException or InvalidOperationException) { }
			}
		}
	}
#pragma warning restore GHCP001



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a client that uses the current user's Copilot sign-in.</summary>
	/// <returns>Returns a caller-owned Copilot client.</returns>
	internal static CopilotClient _NewClient()
	{
		return _CreateClient();
	}


#pragma warning disable GHCP001
	/// <summary>Creates the session options for a chat.</summary>
	/// <param name="model">Model ID.</param>
	/// <param name="instructions">System instructions that replace the runtime's own, NULL to keep them.</param>
	/// <param name="tools">Tools the model may call; the session invokes them and allows nothing else.</param>
	/// <returns>Returns the session options.</returns>
	internal static SessionConfig _ChatSession(string model, string? instructions, IReadOnlyList<AIFunction> tools)
	{
		HashSet<string> names = tools.Select(m => m.Name).ToHashSet(StringComparer.Ordinal);
		SessionConfig rval = _Session(model);

		rval.Streaming = true;
		if(instructions is not null) { rval.SystemMessage = new SystemMessageConfig { Mode = SystemMessageMode.Replace, Content = instructions }; }
		if(tools.Count > 0)
		{
			rval.Tools = [.. tools];
			rval.AvailableTools = [.. names];
		}
		rval.OnPermissionRequest = (m, _) => Task.FromResult<PermissionDecision>(((m is PermissionRequestCustomTool t) && names.Contains(t.ToolName ?? string.Empty))
			? new PermissionDecisionApproveOnce()
			: new PermissionDecisionDeniedNoApprovalRuleAndCouldNotRequestFromUser());
		return rval;
	}
#pragma warning restore GHCP001


	/// <summary>Uses the existing Copilot account or signs in and lists its available models.</summary>
	/// <param name="openBrowser">Optional browser launcher. Null to check an existing sign-in only.</param>
	/// <param name="token">Cancellation token.</param>
	/// <returns>Returns the signed-in account and model IDs, or null if sign-in is required.</returns>
	internal static async Task<(string _Login, string[] _Models)?> _ConnectAsync(Action<Uri>? openBrowser, CancellationToken token)
	{
		await using CopilotClient client = _CreateClient();
		using CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
		timeout.CancelAfter(TimeSpan.FromSeconds(20));
		await client.StartAsync(timeout.Token).ConfigureAwait(false);
		if(openBrowser != null)
		{
			timeout.CancelAfter(TimeSpan.FromMinutes(5));
			await _SignInAsync(client, openBrowser, timeout.Token).ConfigureAwait(false);
			timeout.CancelAfter(TimeSpan.FromSeconds(20));
		}
		GetAuthStatusResponse account = await client.GetAuthStatusAsync(timeout.Token).ConfigureAwait(false);
		if(!account.IsAuthenticated) { return null; }
		IList<ModelInfo> models = await client.ListModelsAsync(timeout.Token).ConfigureAwait(false);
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
		AssistantMessageEvent? answer = await session.SendAndWaitAsync(prompt, duration, cancellationToken: timeout.Token)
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
