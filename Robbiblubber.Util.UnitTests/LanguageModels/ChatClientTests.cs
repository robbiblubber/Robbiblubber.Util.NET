namespace Robbiblubber.Util.UnitTests.LanguageModels;

using System.Net;
using System.Text;
using System.Text.Json;

using Microsoft.Extensions.AI;

using NUnit.Framework;

using Robbiblubber.Util.LanguageModels;



/// <summary>This class tests the chat clients of the language models library.</summary>
[TestFixture]
public class ChatClientTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a server-sent event stream.</summary>
	/// <param name="chunks">JSON chunks.</param>
	/// <returns>Returns the response body.</returns>
	private static string _Stream(params string[] chunks)
	{
		StringBuilder rval = new();
		foreach(string i in chunks) { rval.Append("data: ").Append(i).Append("\n\n"); }
		rval.Append("data: [DONE]\n\n");
		return rval.ToString();
	}


	/// <summary>Creates a client that answers with the given responses in order.</summary>
	/// <param name="handler">Handler that receives the requests.</param>
	/// <param name="modern">Determines if the provider expects max_completion_tokens.</param>
	/// <returns>Returns the client.</returns>
	private static _OpenAiChatClient _CreateClient(_Handler handler, bool modern = false)
	{
		return new(new HttpClient(handler) { BaseAddress = new Uri("http://127.0.0.1:11434/v1/") }, "test-model", modern, false, "secret-key", "ollama");
	}


	/// <summary>Collects the updates of a streamed response.</summary>
	/// <param name="client">Client.</param>
	/// <param name="messages">Messages.</param>
	/// <param name="options">Options.</param>
	/// <returns>Returns the updates.</returns>
	private static async Task<List<ChatResponseUpdate>> _CollectAsync(IChatClient client, IEnumerable<ChatMessage> messages, ChatOptions? options = null)
	{
		List<ChatResponseUpdate> rval = [];
		await foreach(ChatResponseUpdate i in client.GetStreamingResponseAsync(messages, options)) { rval.Add(i); }
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Text chunks are streamed, and the instructions are sent as a system message.</summary>
	[Test]
	public async Task OpenAi_StreamsText()
	{
		_Handler handler = new(_Stream("{\"id\":\"r1\",\"choices\":[{\"delta\":{\"role\":\"assistant\",\"content\":\"Hel\"}}]}",
									   "{\"id\":\"r1\",\"choices\":[{\"delta\":{\"content\":\"lo\"},\"finish_reason\":\"stop\"}]}"));
		using _OpenAiChatClient client = _CreateClient(handler);

		List<ChatResponseUpdate> updates = await _CollectAsync(client, [new(ChatRole.User, "Hi")], new() { Instructions = "Be brief." });

		Assert.That(string.Concat(updates.Select(m => m.Text)), Is.EqualTo("Hello"));
		Assert.That(updates[^1].FinishReason, Is.EqualTo(ChatFinishReason.Stop));

		using JsonDocument request = JsonDocument.Parse(handler._Requests[0]);
		Assert.That(request.RootElement.GetProperty("model").GetString(), Is.EqualTo("test-model"));
		Assert.That(request.RootElement.GetProperty("stream").GetBoolean(), Is.True);
		JsonElement messages = request.RootElement.GetProperty("messages");
		Assert.That(messages[0].GetProperty("role").GetString(), Is.EqualTo("system"));
		Assert.That(messages[0].GetProperty("content").GetString(), Is.EqualTo("Be brief."));
		Assert.That(messages[1].GetProperty("content").GetString(), Is.EqualTo("Hi"));
	}


	/// <summary>The reasoning effort is sent, and left out from then on if the provider rejects it.</summary>
	[Test]
	public async Task OpenAi_ReasoningEffort()
	{
		string answer = _Stream("{\"choices\":[{\"delta\":{\"content\":\"OK\"},\"finish_reason\":\"stop\"}]}");
		ChatOptions options = new() { Reasoning = new() { Effort = ReasoningEffort.Low } };

		_Handler handler = new(answer);
		using(_OpenAiChatClient client = _CreateClient(handler)) { await client.GetResponseAsync([new(ChatRole.User, "Hi")], options); }
		Assert.That(handler._Requests.Single(), Does.Contain("\"reasoning_effort\":\"low\""));

		handler = new(answer, answer) { _RejectEffort = true };
		using(_OpenAiChatClient client = _CreateClient(handler))
		{
			Assert.That((await client.GetResponseAsync([new(ChatRole.User, "Hi")], options)).Text, Is.EqualTo("OK"));
			Assert.That((await client.GetResponseAsync([new(ChatRole.User, "Hi")], options)).Text, Is.EqualTo("OK"));
		}
		Assert.That(handler._Requests.Select(m => m.Contains("reasoning_effort")), Is.EqualTo(new[] { true, false, false }));
	}


	/// <summary>Copilot models get the nearest reasoning effort they support.</summary>
	/// <param name="effort">Requested effort.</param>
	/// <param name="supported">Supported efforts.</param>
	/// <param name="expected">Expected effort.</param>
	[TestCase("low", "low,medium,high", "low")]
	[TestCase("low", "medium,high", "medium")]
	[TestCase("xhigh", "low,high", "high")]
	[TestCase("low", "", null)]
	[TestCase(null, "low,medium", null)]
	public void Copilot_ReasoningEffort(string? effort, string supported, string? expected)
	{
		Assert.That(_CopilotChatClient._SelectEffort(effort, supported.Split(',', StringSplitOptions.RemoveEmptyEntries)), Is.EqualTo(expected));
	}


	/// <summary>The complete response collects the streamed text.</summary>
	[Test]
	public async Task OpenAi_GetResponseCollectsText()
	{
		_Handler handler = new(_Stream("{\"choices\":[{\"delta\":{\"content\":\"SELECT 1\"},\"finish_reason\":\"stop\"}]}"));
		using _OpenAiChatClient client = _CreateClient(handler);

		ChatResponse response = await client.GetResponseAsync([new(ChatRole.User, "Hi")]);

		Assert.That(response.Text, Is.EqualTo("SELECT 1"));
		Assert.That(response.FinishReason, Is.EqualTo(ChatFinishReason.Stop));
	}


	/// <summary>An AIFunction tool is invoked, and the conversation continues with its result.</summary>
	[Test]
	public async Task OpenAi_InvokesTools()
	{
		string? table = null;
		AIFunction function = AIFunctionFactory.Create((string name) => { table = name; return "id INTEGER, name TEXT"; }, "get_columns", "Returns the columns of a table.");

		_Handler handler = new(
			_Stream("{\"choices\":[{\"delta\":{\"tool_calls\":[{\"index\":0,\"id\":\"call1\",\"type\":\"function\",\"function\":{\"name\":\"get_columns\",\"arguments\":\"{\\\"na\"}}]}}]}",
					"{\"choices\":[{\"delta\":{\"tool_calls\":[{\"index\":0,\"function\":{\"arguments\":\"me\\\":\\\"customers\\\"}\"}}]},\"finish_reason\":\"tool_calls\"}]}"),
			_Stream("{\"choices\":[{\"delta\":{\"content\":\"Two columns.\"},\"finish_reason\":\"stop\"}]}"));
		using _OpenAiChatClient client = _CreateClient(handler);

		List<ChatResponseUpdate> updates = await _CollectAsync(client, [new(ChatRole.User, "Columns of customers?")], new() { Tools = [function] });

		Assert.That(table, Is.EqualTo("customers"));
		Assert.That(handler._Requests, Has.Count.EqualTo(2));

		FunctionCallContent call = updates.SelectMany(m => m.Contents).OfType<FunctionCallContent>().Single();
		Assert.That(call.Name, Is.EqualTo("get_columns"));
		Assert.That(call.InformationalOnly, Is.True);
		FunctionResultContent result = updates.SelectMany(m => m.Contents).OfType<FunctionResultContent>().Single();
		Assert.That(result.CallId, Is.EqualTo("call1"));
		Assert.That(string.Concat(updates.Select(m => m.Text)), Is.EqualTo("Two columns."));
		Assert.That(updates[^1].FinishReason, Is.EqualTo(ChatFinishReason.Stop));

		using JsonDocument second = JsonDocument.Parse(handler._Requests[1]);
		JsonElement messages = second.RootElement.GetProperty("messages");
		Assert.That(messages.GetArrayLength(), Is.EqualTo(3));
		Assert.That(messages[1].GetProperty("tool_calls")[0].GetProperty("id").GetString(), Is.EqualTo("call1"));
		Assert.That(messages[2].GetProperty("role").GetString(), Is.EqualTo("tool"));
		Assert.That(messages[2].GetProperty("tool_call_id").GetString(), Is.EqualTo("call1"));
		Assert.That(messages[2].GetProperty("content").GetString(), Does.Contain("id INTEGER"));
		Assert.That(second.RootElement.GetProperty("tools")[0].GetProperty("function").GetProperty("name").GetString(), Is.EqualTo("get_columns"));
	}


	/// <summary>A tool exception is passed to the model as an error result.</summary>
	[Test]
	public async Task OpenAi_ToolErrorGoesToModel()
	{
		AIFunction function = AIFunctionFactory.Create(string () => throw new InvalidOperationException("Denied by user."), "run_query");

		_Handler handler = new(
			_Stream("{\"choices\":[{\"delta\":{\"tool_calls\":[{\"index\":0,\"id\":\"c\",\"function\":{\"name\":\"run_query\",\"arguments\":\"{}\"}}]},\"finish_reason\":\"tool_calls\"}]}"),
			_Stream("{\"choices\":[{\"delta\":{\"content\":\"OK\"},\"finish_reason\":\"stop\"}]}"));
		using _OpenAiChatClient client = _CreateClient(handler);

		await _CollectAsync(client, [new(ChatRole.User, "Run it")], new() { Tools = [function] });

		using JsonDocument second = JsonDocument.Parse(handler._Requests[1]);
		Assert.That(second.RootElement.GetProperty("messages")[2].GetProperty("content").GetString(), Does.Contain("Denied by user."));
	}


	/// <summary>A call of a declaration-only tool ends the response and is left to the caller.</summary>
	[Test]
	public async Task OpenAi_DeclarationOnlyToolEndsResponse()
	{
		AIFunctionDeclaration declaration = AIFunctionFactory.Create((string sql) => sql, "propose_sql").AsDeclarationOnly();

		_Handler handler = new(_Stream("{\"choices\":[{\"delta\":{\"tool_calls\":[{\"index\":0,\"id\":\"c\",\"function\":{\"name\":\"propose_sql\",\"arguments\":\"{\\\"sql\\\":\\\"SELECT 1\\\"}\"}}]},\"finish_reason\":\"tool_calls\"}]}"));
		using _OpenAiChatClient client = _CreateClient(handler);

		List<ChatResponseUpdate> updates = await _CollectAsync(client, [new(ChatRole.User, "Propose")], new() { Tools = [declaration] });

		Assert.That(handler._Requests, Has.Count.EqualTo(1));
		Assert.That(updates[^1].FinishReason, Is.EqualTo(ChatFinishReason.ToolCalls));
		FunctionCallContent call = updates.SelectMany(m => m.Contents).OfType<FunctionCallContent>().Single();
		Assert.That(call.InformationalOnly, Is.False);
		Assert.That(call.Arguments!["sql"]?.ToString(), Is.EqualTo("SELECT 1"));
	}


	/// <summary>The output limit uses the parameter the provider expects.</summary>
	[TestCase(false, "max_tokens")]
	[TestCase(true, "max_completion_tokens")]
	public async Task OpenAi_MaxOutputTokens(bool modern, string parameter)
	{
		_Handler handler = new(_Stream("{\"choices\":[{\"delta\":{\"content\":\"x\"},\"finish_reason\":\"length\"}]}"));
		using _OpenAiChatClient client = _CreateClient(handler, modern);

		List<ChatResponseUpdate> updates = await _CollectAsync(client, [new(ChatRole.User, "Hi")], new() { MaxOutputTokens = 77 });

		using JsonDocument request = JsonDocument.Parse(handler._Requests[0]);
		Assert.That(request.RootElement.GetProperty(parameter).GetInt32(), Is.EqualTo(77));
		Assert.That(updates[^1].FinishReason, Is.EqualTo(ChatFinishReason.Length));
	}


	/// <summary>A quota error is reported as HTTP 429.</summary>
	[Test]
	public async Task OpenAi_RateLimitThrows()
	{
		_Handler handler = new(HttpStatusCode.TooManyRequests, "{\"error\":{\"code\":\"rate_limit_exceeded\"}}");
		using _OpenAiChatClient client = _CreateClient(handler);

		HttpRequestException? ex = await Assert.CatchAsync<HttpRequestException>(async () => await _CollectAsync(client, [new(ChatRole.User, "Hi")]));
		Assert.That(ex!.StatusCode, Is.EqualTo(HttpStatusCode.TooManyRequests));
	}


	/// <summary>The metadata names the provider and the model.</summary>
	[Test]
	public void OpenAi_Metadata()
	{
		using _OpenAiChatClient client = _CreateClient(new _Handler());
		ChatClientMetadata? metadata = client.GetService<ChatClientMetadata>();

		Assert.That(metadata?.ProviderName, Is.EqualTo("ollama"));
		Assert.That(metadata?.DefaultModelId, Is.EqualTo("test-model"));
	}


	/// <summary>A configuration without a model cannot create a chat client.</summary>
	[Test]
	public void Configuration_RequiresModel()
	{
		ModelConfiguration configuration = new() { Provider = ModelProvider.OLLAMA };
		Assert.Throws<InvalidOperationException>(() => configuration.CreateChatClient());
	}


	/// <summary>A disabled status cannot create a chat client.</summary>
	[Test]
	public void Status_DisabledThrows()
	{
		ModelConfiguration configuration = new() { Provider = ModelProvider.OLLAMA, OllamaModel = "llama3.2" };
		Assert.Throws<InvalidOperationException>(() => configuration.GetStatus(false).CreateChatClient());
	}


	/// <summary>An enabled Ollama status creates a chat client.</summary>
	[Test]
	public void Status_CreatesClient()
	{
		ModelConfiguration configuration = new() { Provider = ModelProvider.OLLAMA, OllamaModel = "llama3.2" };
		using IChatClient client = configuration.GetStatus(true).CreateChatClient();
		Assert.That(client.GetService<ChatClientMetadata>()?.DefaultModelId, Is.EqualTo("llama3.2"));
	}


	/// <summary>A Copilot status with a model creates a chat client without starting the runtime.</summary>
	[Test]
	public void Status_CreatesCopilotClient()
	{
		ModelConfiguration configuration = new() { Provider = ModelProvider.GITHUB_COPILOT, CopilotModel = "gpt-5" };
		using IChatClient client = configuration.GetStatus(true).CreateChatClient();
		Assert.That(client.GetService<ChatClientMetadata>()?.ProviderName, Is.EqualTo("github-copilot"));
	}


	/// <summary>Accounts are named after the user, with the host if it is not GitHub.com.</summary>
	[Test]
	public void Copilot_AccountName()
	{
		Assert.That(_Copilot._AccountName("octocat", "https://github.com"), Is.EqualTo("octocat"));
		Assert.That(_Copilot._AccountName("octocat", null), Is.EqualTo("octocat"));
		Assert.That(_Copilot._AccountName("octocat", "https://example.ghe.com"), Is.EqualTo("octocat@example.ghe.com"));
		Assert.That(_Copilot._AccountName(null, "https://github.com"), Is.Empty);
	}


	/// <summary>The sign-in page lets the user choose an account.</summary>
	[Test]
	public void Copilot_AccountPicker()
	{
		Uri address = _Copilot._WithAccountPicker(new Uri("https://github.com/login/oauth/authorize?client_id=x&redirect_uri=http%3A%2F%2F127.0.0.1%3A1%2Fcallback&scope=a%2Bb"));

		Assert.That(address.AbsoluteUri, Is.EqualTo("https://github.com/login/oauth/authorize?client_id=x&redirect_uri=http%3A%2F%2F127.0.0.1%3A1%2Fcallback&scope=a%2Bb&prompt=select_account"));
		Assert.That(_Copilot._WithAccountPicker(address), Is.EqualTo(address));
	}


	/// <summary>A request that continues the known conversation sends only the new user messages.</summary>
	[Test]
	public void Copilot_Continuation()
	{
		List<(ChatRole Role, string Text)> known = [(ChatRole.User, "A"), (ChatRole.Assistant, "B")];

		Assert.That(_CopilotChatClient._GetContinuation(known, [(ChatRole.User, "A"), (ChatRole.Assistant, "B"), (ChatRole.User, "C")]), Is.EqualTo(new[] { "C" }));
		Assert.That(_CopilotChatClient._GetContinuation(known, [(ChatRole.User, "A"), (ChatRole.Assistant, "X"), (ChatRole.User, "C")]), Is.Null);
		Assert.That(_CopilotChatClient._GetContinuation(known, [(ChatRole.User, "A"), (ChatRole.Assistant, "B")]), Is.Null);
		Assert.That(_CopilotChatClient._GetContinuation([], [(ChatRole.User, "A")]), Is.Null);
	}


	/// <summary>Tool messages and empty messages are not part of the transcript.</summary>
	[Test]
	public void Copilot_TranscriptSkipsTools()
	{
		List<ChatMessage> messages =
		[
			new(ChatRole.System, "S"),
			new(ChatRole.User, "A"),
			new(ChatRole.Assistant, [new FunctionCallContent("c", "t", null)]),
			new(ChatRole.Tool, [new FunctionResultContent("c", "r")]),
			new(ChatRole.Assistant, "B")
		];

		Assert.That(_CopilotChatClient._GetTranscript(messages), Is.EqualTo(new List<(ChatRole, string)> { (ChatRole.User, "A"), (ChatRole.Assistant, "B") }));
	}


	/// <summary>A new session receives earlier messages as a transcript.</summary>
	[Test]
	public void Copilot_StartPrompt()
	{
		Assert.That(_CopilotChatClient._GetStartPrompt([(ChatRole.User, "Hi")]), Is.EqualTo("Hi"));

		string prompt = _CopilotChatClient._GetStartPrompt([(ChatRole.User, "A"), (ChatRole.Assistant, "B"), (ChatRole.User, "C")]);
		Assert.That(prompt, Does.Contain("User: A"));
		Assert.That(prompt, Does.Contain("Assistant: B"));
		Assert.That(prompt, Does.EndWith("Current message:\n\nC"));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [class] _Handler                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>This class implements an HTTP handler that answers with prepared responses.</summary>
	private sealed class _Handler: HttpMessageHandler
	{
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// private members                                                                                              //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////

		/// <summary>Prepared responses.</summary>
		private readonly Queue<(HttpStatusCode Status, string Body)> _Responses = new();



		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// constructors                                                                                                 //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////

		/// <summary>Creates a new instance of this class.</summary>
		/// <param name="bodies">Bodies of successful event stream responses.</param>
		public _Handler(params string[] bodies)
		{
			foreach(string i in bodies) { _Responses.Enqueue((HttpStatusCode.OK, i)); }
		}


		/// <summary>Creates a new instance of this class.</summary>
		/// <param name="status">Status code.</param>
		/// <param name="body">Response body.</param>
		public _Handler(HttpStatusCode status, string body)
		{
			_Responses.Enqueue((status, body));
		}



		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// internal properties                                                                                          //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////

		/// <summary>Gets the request bodies.</summary>
		internal List<string> _Requests { get; } = [];


		/// <summary>Gets or sets if requests with a reasoning effort are rejected.</summary>
		internal bool _RejectEffort { get; set; }



		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// [override] HttpMessageHandler                                                                                //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////

		/// <inheritdoc/>
		protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
		{
			Assert.That(request.RequestUri?.AbsolutePath, Is.EqualTo("/v1/chat/completions"));
			_Requests.Add((request.Content is null) ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken));
			if(_RejectEffort && _Requests[^1].Contains("reasoning_effort")) { return new(HttpStatusCode.BadRequest) { Content = new StringContent("{\"error\":{\"message\":\"no thinking\"}}") }; }

			(HttpStatusCode status, string body) = _Responses.Dequeue();
			return new(status) { Content = new StringContent(body, Encoding.UTF8, ((status == HttpStatusCode.OK) ? "text/event-stream" : "application/json")) };
		}
	}
}
