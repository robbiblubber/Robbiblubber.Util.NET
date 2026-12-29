namespace Robbiblubber.Util.LanguageModels;

using System.Runtime.CompilerServices;
using System.Text;
using System.Threading.Channels;

using Microsoft.Copilot;
using Microsoft.Copilot.Rpc;

using Microsoft.Extensions.AI;



/// <summary>This class implements a chat client for GitHub Copilot.</summary>
/// <remarks><para>A Copilot session keeps the conversation. As long as the caller continues the same conversation (the messages
///          start with the messages already sent and the answers received), only the new user messages are sent. Otherwise a new
///          session is started, and earlier messages are passed to it as a transcript.</para>
///          <para>The session invokes the tools itself; they must be <see cref="AIFunction"/> instances. The runtime's built-in
///          tools are not available. A continued session calls the tools of the current request, even if they are other instances
///          than the ones the session was started with. The updates report each call
///          (<see cref="FunctionCallContent.InformationalOnly"/> is set) and its completion.</para>
///          <para>One response is processed at a time; further requests wait.</para></remarks>
internal sealed class _CopilotChatClient: IChatClient, IAsyncDisposable
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Name of the account, an empty string for the default account of the runtime.</summary>
	private readonly string _Account;


	/// <summary>Model ID.</summary>
	private readonly string _Model;


	/// <summary>Client metadata.</summary>
	private readonly ChatClientMetadata _Metadata;


	/// <summary>Serializes the requests.</summary>
	private readonly SemaphoreSlim _Lock = new(1, 1);


	/// <summary>Copilot client, NULL until the first request.</summary>
	private CopilotClient? _Client = null;


#pragma warning disable MCPSDK001
	/// <summary>Account of the current client, NULL for the default account of the runtime.</summary>
	private AccountAllUsers? _User = null;
#pragma warning restore MCPSDK001


	/// <summary>Current session, NULL if there is none.</summary>
	private CopilotSession? _Session = null;


	/// <summary>Instructions and tool names the current session was created with.</summary>
	private string? _SessionKey = null;


	/// <summary>Reasoning efforts by model, as far as they have been requested.</summary>
	private readonly Dictionary<string, IReadOnlyList<string>> _Efforts = new(StringComparer.Ordinal);


	/// <summary>Conversation the current session knows, as returned by <see cref="_GetTranscript"/>.</summary>
	private List<(ChatRole Role, string Text)> _Known = [];


	/// <summary>Tools of the current request by name; the tools registered in the session call these.</summary>
	private Dictionary<string, AIFunction> _Tools = new(StringComparer.Ordinal);


	/// <summary>Determines if the client has been disposed.</summary>
	private bool _Disposed = false;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="account">Name of the account, an empty string for the default account of the runtime.</param>
	/// <param name="model">Model ID.</param>
	internal _CopilotChatClient(string account, string model)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(model);
		_Account = account;
		_Model = model;
		_Metadata = new("github-copilot", null, model);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Returns the user and assistant texts of a conversation; tool messages and empty messages are left out.</summary>
	/// <param name="messages">Messages.</param>
	/// <returns>Returns the transcript.</returns>
	internal static List<(ChatRole Role, string Text)> _GetTranscript(IEnumerable<ChatMessage> messages)
	{
		List<(ChatRole Role, string Text)> rval = [];
		foreach(ChatMessage i in messages)
		{
			if((i.Role != ChatRole.User) && (i.Role != ChatRole.Assistant)) { continue; }
			string text = i.Text;
			if(!string.IsNullOrWhiteSpace(text)) { rval.Add((i.Role, text)); }
		}
		return rval;
	}


	/// <summary>Determines which part of a conversation is new for a session.</summary>
	/// <param name="known">Conversation the session knows.</param>
	/// <param name="transcript">Conversation of the request.</param>
	/// <returns>Returns the new user texts, NULL if the request does not continue the known conversation.</returns>
	internal static List<string>? _GetContinuation(IReadOnlyList<(ChatRole Role, string Text)> known, IReadOnlyList<(ChatRole Role, string Text)> transcript)
	{
		if((known.Count == 0) || (transcript.Count <= known.Count)) { return null; }
		for(int i = 0; i < known.Count; i++)
		{
			if((known[i].Role != transcript[i].Role) || (!string.Equals(known[i].Text.Trim(), transcript[i].Text.Trim(), StringComparison.Ordinal))) { return null; }
		}

		List<string> rval = [];
		for(int i = known.Count; i < transcript.Count; i++)
		{
			if(transcript[i].Role != ChatRole.User) { return null; }
			rval.Add(transcript[i].Text);
		}
		return rval;
	}


	/// <summary>Chooses the reasoning effort for a model.</summary>
	/// <param name="effort">Requested effort, NULL for the default of the model.</param>
	/// <param name="supported">Efforts that the model supports.</param>
	/// <returns>Returns the requested effort, or the nearest one that the model supports, preferably a higher one; NULL for the default.</returns>
	internal static string? _SelectEffort(string? effort, IReadOnlyList<string> supported)
	{
		string[] order = ["none", "minimal", "low", "medium", "high", "xhigh", "max"];
		int n = Array.IndexOf(order, effort);

		if(n < 0) { return null; }
		return (order.Skip(n).FirstOrDefault(supported.Contains) ?? order.Take(n).LastOrDefault(supported.Contains));
	}


	/// <summary>Creates the prompt that starts a session for an existing conversation.</summary>
	/// <param name="transcript">Conversation of the request.</param>
	/// <returns>Returns the prompt.</returns>
	internal static string _GetStartPrompt(IReadOnlyList<(ChatRole Role, string Text)> transcript)
	{
		int last = transcript.Count;
		while((last > 0) && (transcript[last - 1].Role == ChatRole.User)) { last--; }

		string current = string.Join("\n\n", transcript.Skip(last).Select(m => m.Text));
		if(last == 0) { return current; }

		StringBuilder rval = new("Earlier messages of this conversation:\n\n");
		foreach((ChatRole Role, string Text) i in transcript.Take(last))
		{
			rval.Append((i.Role == ChatRole.User) ? "User: " : "Assistant: ").Append(i.Text).Append("\n\n");
		}
		rval.Append("Current message:\n\n").Append(current);
		return rval.ToString();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Closes the current session.</summary>
	/// <returns>Returns a task that completes when the session has been closed.</returns>
	private async Task _CloseSessionAsync()
	{
		CopilotSession? session = _Session;
		_Session = null;
		_SessionKey = null;
		_Known = [];
		if(session is not null)
		{
			try { await session.DisposeAsync().ConfigureAwait(false); }
			catch(Exception) {}
		}
	}


	/// <summary>Returns a started client with a signed-in account.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the client.</returns>
	private async Task<CopilotClient> _GetClientAsync(CancellationToken cancellationToken)
	{
		if(_Client is not null) { return _Client; }

		CopilotClient client = _Copilot._NewClient();
		try
		{
			using CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
			timeout.CancelAfter(TimeSpan.FromSeconds(30));
			await client.StartAsync(timeout.Token).ConfigureAwait(false);
			_User = await _Copilot._FindAccountAsync(client, _Account, timeout.Token).ConfigureAwait(false);
		}
		catch
		{
			await client.DisposeAsync().ConfigureAwait(false);
			throw;
		}
		return (_Client = client);
	}


	/// <summary>Releases the client and the session.</summary>
	/// <returns>Returns a task that completes when everything has been released.</returns>
	private async Task _ReleaseAsync()
	{
		await _CloseSessionAsync().ConfigureAwait(false);
		CopilotClient? client = _Client;
		_Client = null;
		if(client is not null)
		{
			try { await client.DisposeAsync().ConfigureAwait(false); }
			catch(Exception) {}
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IChatClient                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public async Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
	{
		return await GetStreamingResponseAsync(messages, options, cancellationToken).ToChatResponseAsync(cancellationToken).ConfigureAwait(false);
	}


	/// <inheritdoc/>
	public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null,
																			   [EnumeratorCancellation] CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(messages);
		ObjectDisposedException.ThrowIf(_Disposed, this);

		List<ChatMessage> list = messages.ToList();
		if((options?.Tools ?? []).Any(m => m is not AIFunction))
		{
			throw new NotSupportedException("GitHub Copilot invokes tools itself; pass AIFunction instances.");
		}
		AIFunction[] tools = (options?.Tools?.OfType<AIFunction>().ToArray() ?? []);

		string? instructions = string.Join("\n\n", new[] { options?.Instructions }.Concat(list.Where(m => m.Role == ChatRole.System).Select(m => m.Text))
																				.Where(m => !string.IsNullOrWhiteSpace(m)));
		if(instructions.Length == 0) { instructions = null; }
		string model = (string.IsNullOrWhiteSpace(options?.ModelId) ? _Model : options.ModelId);
		string? effort = _OpenAiChatClient._GetEffort(options?.Reasoning?.Effort);
		string key = (instructions ?? string.Empty) + "\0" + effort + "\0" + string.Join("\0", tools.Select(m => m.Name + "\0" + m.JsonSchema.GetRawText()));
		List<(ChatRole Role, string Text)> transcript = _GetTranscript(list);
		if((transcript.Count == 0) || (transcript[^1].Role != ChatRole.User)) { throw new ArgumentException("The conversation must end with a user message.", nameof(messages)); }

		await _Lock.WaitAsync(cancellationToken).ConfigureAwait(false);
		try
		{
			CopilotClient client = await _GetClientAsync(cancellationToken).ConfigureAwait(false);
			_Tools = tools.ToDictionary(m => m.Name, StringComparer.Ordinal);

			List<string>? continuation = ((_Session is not null) && (_SessionKey == key)) ? _GetContinuation(_Known, transcript) : null;
			string prompt;
			if(continuation is null)
			{
				await _CloseSessionAsync().ConfigureAwait(false);
				if(effort is not null)
				{
					if(!_Efforts.TryGetValue(model, out IReadOnlyList<string>? efforts))
					{
						_Efforts[model] = efforts = await _Copilot._GetEffortsAsync(client, model, _User, cancellationToken).ConfigureAwait(false);
					}
					effort = _SelectEffort(effort, efforts);
				}
				_Session = await _Copilot._CreateSessionAsync(client, _Copilot._ChatSession(model, instructions, tools.Select(m => (AIFunction) new _Tool(this, m)).ToArray(), effort),
															  _User, cancellationToken).ConfigureAwait(false);
				_SessionKey = key;
				prompt = _GetStartPrompt(transcript);
			}
			else { prompt = string.Join("\n\n", continuation); }

			CopilotSession session = _Session!;
			string responseId = Guid.NewGuid().ToString("N");
			string messageId = responseId;
			Channel<ChatResponseUpdate> updates = Channel.CreateUnbounded<ChatResponseUpdate>(new() { SingleReader = true });
			StringBuilder answer = new();
			bool deltas = false;

			using IDisposable subscription = session.On<SessionEvent>(e =>
			{
				if(!string.IsNullOrEmpty(e.AgentId)) { return; }
				switch(e)
				{
					case AssistantMessageDeltaEvent d when (d.Data?.DeltaContent is { Length: > 0 } delta):
						deltas = true;
						answer.Append(delta);
						updates.Writer.TryWrite(new(ChatRole.Assistant, delta) { ResponseId = responseId, MessageId = messageId, ModelId = _Model });
						break;
					case AssistantMessageEvent a when (!deltas) && (a.Data?.Content is { Length: > 0 } content):
						answer.Append(content);
						updates.Writer.TryWrite(new(ChatRole.Assistant, content) { ResponseId = responseId, MessageId = messageId, ModelId = _Model });
						break;
					case AssistantMessageEvent:
						deltas = false;
						break;
					case ToolExecutionStartEvent s:
						updates.Writer.TryWrite(new(ChatRole.Assistant, [new FunctionCallContent((s.Data?.ToolCallId ?? string.Empty), (s.Data?.ToolName ?? string.Empty), null)
																		 { InformationalOnly = true }])
												{ ResponseId = responseId, MessageId = messageId, ModelId = _Model });
						break;
					case ToolExecutionCompleteEvent c:
						updates.Writer.TryWrite(new(ChatRole.Tool, [new FunctionResultContent((c.Data?.ToolCallId ?? string.Empty), ((c.Data?.Success == true) ? "completed" : "failed"))])
												{ ResponseId = responseId, MessageId = Guid.NewGuid().ToString("N"), ModelId = _Model });
						break;
					case SessionErrorEvent x:
						updates.Writer.TryComplete(new InvalidOperationException((x.Data?.Message is { Length: > 0 } message) ? message : "GitHub Copilot reported an error."));
						break;
					case SessionIdleEvent:
						updates.Writer.TryComplete();
						break;
				}
			});

			bool completed = false;
			try
			{
				await session.SendAsync(new MessageOptions { Prompt = prompt }, cancellationToken).ConfigureAwait(false);
				await foreach(ChatResponseUpdate i in updates.Reader.ReadAllAsync(cancellationToken).ConfigureAwait(false)) { yield return i; }
				completed = true;
			}
			finally
			{
				if(!completed)
				{
					// The answer is incomplete; the session would continue with it, so it is not used again.
					if(cancellationToken.IsCancellationRequested)
					{
						try { await session.AbortAsync(CancellationToken.None).ConfigureAwait(false); }
						catch(Exception) {}
					}
					await _CloseSessionAsync().ConfigureAwait(false);
				}
			}

			_Known = transcript;
			if(answer.Length > 0) { _Known.Add((ChatRole.Assistant, answer.ToString())); }
			yield return new(ChatRole.Assistant, (string?) null) { ResponseId = responseId, MessageId = messageId, ModelId = _Model, FinishReason = ChatFinishReason.Stop };
		}
		finally { _Lock.Release(); }
	}


	/// <inheritdoc/>
	public object? GetService(Type serviceType, object? serviceKey = null)
	{
		ArgumentNullException.ThrowIfNull(serviceType);
		if(serviceKey is not null) { return null; }
		if(serviceType == typeof(ChatClientMetadata)) { return _Metadata; }
		return (serviceType.IsInstanceOfType(this) ? this : null);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IAsyncDisposable                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public async ValueTask DisposeAsync()
	{
		if(_Disposed) { return; }
		_Disposed = true;
		await _ReleaseAsync().ConfigureAwait(false);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IDisposable                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>The Copilot runtime is stopped in the background, so that a call on the UI thread does not block.</remarks>
	public void Dispose()
	{
		if(_Disposed) { return; }
		_Disposed = true;
		_ = Task.Run(_ReleaseAsync);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [class] _Tool                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>This class implements a tool registered in a session; it calls the tool of the same name of the current request.</summary>
	/// <remarks>Callers create new tool instances for each request and may dispose the old ones, while the session lives on.</remarks>
	private sealed class _Tool: DelegatingAIFunction
	{
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// private members                                                                                              //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////

		/// <summary>Chat client.</summary>
		private readonly _CopilotChatClient _Owner;



		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// constructors                                                                                                 //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////

		/// <summary>Creates a new instance of this class.</summary>
		/// <param name="owner">Chat client.</param>
		/// <param name="function">Tool of the request that starts the session; it provides name, description and schema.</param>
		internal _Tool(_CopilotChatClient owner, AIFunction function): base(function)
		{
			_Owner = owner;
		}



		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// [override] DelegatingAIFunction                                                                              //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////

		/// <inheritdoc/>
		protected override ValueTask<object?> InvokeCoreAsync(AIFunctionArguments arguments, CancellationToken cancellationToken)
		{
			if(!_Owner._Tools.TryGetValue(Name, out AIFunction? current)) { throw new InvalidOperationException($"The tool {Name} is not available."); }
			return current.InvokeAsync(arguments, cancellationToken);
		}
	}
}
