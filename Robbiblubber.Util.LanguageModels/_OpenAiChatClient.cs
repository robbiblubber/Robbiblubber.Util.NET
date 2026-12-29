namespace Robbiblubber.Util.LanguageModels;

using System.Net;
using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;

using Microsoft.Extensions.AI;



/// <summary>This class implements a chat client for Ollama and OpenAI-compatible Chat Completions APIs.</summary>
/// <remarks><para>Responses are streamed with server-sent events. <see cref="GetResponseAsync"/> collects the streamed updates.</para>
///          <para>Tools that are <see cref="AIFunction"/> instances are invoked automatically, and the conversation continues with
///          their results. The updates report each call (<see cref="FunctionCallContent.InformationalOnly"/> is set) and its
///          result. If the model calls a tool that is only a declaration, the response ends with
///          <see cref="ChatFinishReason.ToolCalls"/> and the call is left to the caller.</para></remarks>
internal sealed class _OpenAiChatClient: IChatClient
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Maximum number of tool rounds in one response.</summary>
	private const int _MAX_TOOL_ROUNDS = 16;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Serializer options for request bodies.</summary>
	private static readonly JsonSerializerOptions _JSON = new();



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>HTTP client with base address and authentication.</summary>
	private readonly HttpClient _Client;


	/// <summary>Default model ID.</summary>
	private readonly string _Model;


	/// <summary>Determines if the provider expects max_completion_tokens instead of max_tokens.</summary>
	private readonly bool _Modern;


	/// <summary>Determines if the provider is Azure OpenAI.</summary>
	private readonly bool _Azure;


	/// <summary>API key, kept out of error messages.</summary>
	private readonly string _Secret;


	/// <summary>Client metadata.</summary>
	private readonly ChatClientMetadata _Metadata;


	/// <summary>Determines if the provider has rejected the reasoning effort, so it is no longer sent.</summary>
	private bool _NoEffort = false;


	/// <summary>Determines if the client has been disposed.</summary>
	private bool _Disposed = false;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="configuration">Model configuration.</param>
	internal _OpenAiChatClient(ModelConfiguration configuration): this(configuration.CreateHttpClient(), configuration.Model,
		((!configuration.UseOllama) && (_ModelTest._IsOpenAI(configuration.ApiAddress) || _ModelTest._IsAzureOpenAI(configuration.ApiAddress))),
		((!configuration.UseOllama) && _ModelTest._IsAzureOpenAI(configuration.ApiAddress)),
		(configuration.UseOllama ? string.Empty : configuration.ApiKey),
		(configuration.UseOllama ? "ollama" : "openai"))
	{}


	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="client">HTTP client with base address and authentication; the instance owns it.</param>
	/// <param name="model">Default model ID.</param>
	/// <param name="modern">Determines if the provider expects max_completion_tokens.</param>
	/// <param name="azure">Determines if the provider is Azure OpenAI.</param>
	/// <param name="secret">API key, kept out of error messages.</param>
	/// <param name="providerName">Provider name for the metadata.</param>
	internal _OpenAiChatClient(HttpClient client, string model, bool modern, bool azure, string secret, string providerName)
	{
		ArgumentNullException.ThrowIfNull(client);
		ArgumentException.ThrowIfNullOrWhiteSpace(model);

		_Client = client;
		_Client.Timeout = Timeout.InfiniteTimeSpan;
		_Model = model;
		_Modern = modern;
		_Azure = azure;
		_Secret = (secret ?? string.Empty);
		_Metadata = new(providerName, client.BaseAddress, model);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Returns the text of a message.</summary>
	/// <param name="message">Message.</param>
	/// <returns>Returns the concatenated text contents, NULL if there are none.</returns>
	private static string? _GetText(ChatMessage message)
	{
		StringBuilder rval = new();
		foreach(TextContent i in message.Contents.OfType<TextContent>()) { rval.Append(i.Text); }
		return ((rval.Length == 0) ? null : rval.ToString());
	}


	/// <summary>Serializes a tool result for the model.</summary>
	/// <param name="result">Result content.</param>
	/// <returns>Returns the result text.</returns>
	private static string _GetResultText(FunctionResultContent result)
	{
		if(result.Exception is not null) { return ("Error: " + result.Exception.Message); }
		return result.Result switch
		{
			null => string.Empty,
			string text => text,
			JsonElement json => json.GetRawText(),
			object value => JsonSerializer.Serialize(value, AIJsonUtilities.DefaultOptions)
		};
	}


	/// <summary>Converts the messages to the Chat Completions format.</summary>
	/// <param name="messages">Messages.</param>
	/// <param name="instructions">Additional system instructions, NULL for none.</param>
	/// <returns>Returns the message list.</returns>
	private static List<Dictionary<string, object?>> _CreateMessages(IEnumerable<ChatMessage> messages, string? instructions)
	{
		List<Dictionary<string, object?>> rval = [];
		if(!string.IsNullOrWhiteSpace(instructions)) { rval.Add(new() { ["role"] = "system", ["content"] = instructions }); }

		foreach(ChatMessage i in messages)
		{
			if(i.Role == ChatRole.Tool)
			{
				foreach(FunctionResultContent r in i.Contents.OfType<FunctionResultContent>())
				{
					rval.Add(new() { ["role"] = "tool", ["tool_call_id"] = r.CallId, ["content"] = _GetResultText(r) });
				}
				continue;
			}

			string? text = _GetText(i);
			if(i.Role == ChatRole.Assistant)
			{
				FunctionCallContent[] calls = i.Contents.OfType<FunctionCallContent>().ToArray();
				if((text is null) && (calls.Length == 0)) { continue; }

				Dictionary<string, object?> m = new() { ["role"] = "assistant", ["content"] = text };
				if(calls.Length > 0)
				{
					m["tool_calls"] = calls.Select(n => new Dictionary<string, object?>()
					{
						["id"] = n.CallId,
						["type"] = "function",
						["function"] = new Dictionary<string, object?>()
						{
							["name"] = n.Name,
							["arguments"] = JsonSerializer.Serialize(n.Arguments ?? new Dictionary<string, object?>(), AIJsonUtilities.DefaultOptions)
						}
					}).ToArray();
				}
				rval.Add(m);
				continue;
			}

			if(text is null) { continue; }
			rval.Add(new() { ["role"] = ((i.Role == ChatRole.System) ? "system" : "user"), ["content"] = text });
		}
		return rval;
	}


	/// <summary>Converts the tools to the Chat Completions format.</summary>
	/// <param name="tools">Tools.</param>
	/// <returns>Returns the tool list, NULL if there are no function tools.</returns>
	private static object[]? _CreateTools(IList<AITool>? tools)
	{
		AIFunctionDeclaration[] functions = (tools?.OfType<AIFunctionDeclaration>().ToArray() ?? []);
		if(functions.Length == 0) { return null; }

		return functions.Select(m => (object) new Dictionary<string, object?>()
		{
			["type"] = "function",
			["function"] = new Dictionary<string, object?>()
			{
				["name"] = m.Name,
				["description"] = m.Description,
				["parameters"] = m.JsonSchema
			}
		}).ToArray();
	}


	/// <summary>Converts the tool mode to the Chat Completions format.</summary>
	/// <param name="mode">Tool mode.</param>
	/// <returns>Returns the tool choice, NULL for the provider default.</returns>
	private static object? _CreateToolChoice(ChatToolMode? mode)
	{
		return mode switch
		{
			NoneChatToolMode => "none",
			RequiredChatToolMode { RequiredFunctionName: string name } => new Dictionary<string, object?>()
			{
				["type"] = "function",
				["function"] = new Dictionary<string, object?>() { ["name"] = name }
			},
			RequiredChatToolMode => "required",
			AutoChatToolMode => "auto",
			_ => null
		};
	}


	/// <summary>Converts the response format to the Chat Completions format.</summary>
	/// <param name="format">Response format.</param>
	/// <returns>Returns the response format, NULL for text.</returns>
	private static object? _CreateResponseFormat(ChatResponseFormat? format)
	{
		if(format is not ChatResponseFormatJson json) { return null; }
		if(json.Schema is null) { return new Dictionary<string, object?>() { ["type"] = "json_object" }; }

		return new Dictionary<string, object?>()
		{
			["type"] = "json_schema",
			["json_schema"] = new Dictionary<string, object?>()
			{
				["name"] = (json.SchemaName ?? "response"),
				["description"] = json.SchemaDescription,
				["schema"] = json.Schema.Value
			}
		};
	}


	/// <summary>Converts a reasoning effort to the name that providers use.</summary>
	/// <param name="effort">Reasoning effort.</param>
	/// <returns>Returns the name, NULL for the provider default.</returns>
	internal static string? _GetEffort(ReasoningEffort? effort)
	{
		return effort switch
		{
			ReasoningEffort.None => "none",
			ReasoningEffort.Low => "low",
			ReasoningEffort.Medium => "medium",
			ReasoningEffort.High => "high",
			ReasoningEffort.ExtraHigh => "xhigh",
			_ => null
		};
	}


	/// <summary>Converts a finish reason.</summary>
	/// <param name="reason">Finish reason of the provider.</param>
	/// <returns>Returns the finish reason, NULL if there is none.</returns>
	private static ChatFinishReason? _GetFinishReason(string? reason)
	{
		return reason switch
		{
			null => null,
			"stop" => ChatFinishReason.Stop,
			"length" => ChatFinishReason.Length,
			"tool_calls" or "function_call" => ChatFinishReason.ToolCalls,
			"content_filter" => ChatFinishReason.ContentFilter,
			_ => new ChatFinishReason(reason)
		};
	}


	/// <summary>Parses the arguments of a tool call.</summary>
	/// <param name="callId">Call ID.</param>
	/// <param name="name">Tool name.</param>
	/// <param name="arguments">Arguments as JSON text.</param>
	/// <returns>Returns the call; if the arguments are invalid, the call carries the exception.</returns>
	private static FunctionCallContent _CreateCall(string callId, string name, string arguments)
	{
		try
		{
			Dictionary<string, object?> values = new();
			if(!string.IsNullOrWhiteSpace(arguments))
			{
				using JsonDocument doc = JsonDocument.Parse(arguments);
				if(doc.RootElement.ValueKind != JsonValueKind.Object) { throw new JsonException("The arguments are not a JSON object."); }
				foreach(JsonProperty i in doc.RootElement.EnumerateObject()) { values[i.Name] = i.Value.Clone(); }
			}
			return new(callId, name, values);
		}
		catch(JsonException ex)
		{
			return new(callId, name, null) { Exception = ex };
		}
	}


	/// <summary>Invokes a tool.</summary>
	/// <param name="function">Function.</param>
	/// <param name="call">Call.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the result; exceptions of the tool are passed to the model as an error result.</returns>
	private static async Task<FunctionResultContent> _InvokeAsync(AIFunction? function, FunctionCallContent call, CancellationToken cancellationToken)
	{
		if(function is null) { return new(call.CallId, $"Error: There is no tool named \"{call.Name}\"."); }
		if(call.Exception is not null) { return new(call.CallId, "Error: The arguments are not valid JSON.") { Exception = call.Exception }; }

		try
		{
			object? result = await function.InvokeAsync(new AIFunctionArguments(call.Arguments ?? new Dictionary<string, object?>()), cancellationToken).ConfigureAwait(false);
			return new(call.CallId, result);
		}
		catch(OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
		catch(Exception ex)
		{
			return new(call.CallId, "Error: " + ex.Message) { Exception = ex };
		}
	}


	/// <summary>Reads the events of a streamed response.</summary>
	/// <param name="response">Response.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the JSON payloads of the events.</returns>
	private static async IAsyncEnumerable<JsonElement> _ReadEventsAsync(HttpResponseMessage response, [EnumeratorCancellation] CancellationToken cancellationToken)
	{
		using Stream stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
		using StreamReader reader = new(stream, Encoding.UTF8);

		while(await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false) is string line)
		{
			if(!line.StartsWith("data:", StringComparison.Ordinal)) { continue; }

			string data = line[5..].Trim();
			if(data.Length == 0) { continue; }
			if(data == "[DONE]") { yield break; }

			using JsonDocument doc = JsonDocument.Parse(data);
			yield return doc.RootElement.Clone();
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates the request body.</summary>
	/// <param name="messages">Messages.</param>
	/// <param name="options">Options.</param>
	/// <returns>Returns the request body.</returns>
	private Dictionary<string, object?> _CreateRequest(IEnumerable<ChatMessage> messages, ChatOptions? options)
	{
		Dictionary<string, object?> rval = new()
		{
			["model"] = (string.IsNullOrWhiteSpace(options?.ModelId) ? _Model : options.ModelId),
			["messages"] = _CreateMessages(messages, options?.Instructions),
			["stream"] = true
		};

		if(options is null) { return rval; }

		if(options.Temperature is float temperature) { rval["temperature"] = temperature; }
		if(options.TopP is float topP) { rval["top_p"] = topP; }
		if(options.FrequencyPenalty is float frequency) { rval["frequency_penalty"] = frequency; }
		if(options.PresencePenalty is float presence) { rval["presence_penalty"] = presence; }
		if(options.Seed is long seed) { rval["seed"] = seed; }
		if(options.MaxOutputTokens is int max) { rval[_Modern ? "max_completion_tokens" : "max_tokens"] = max; }
		if(options.StopSequences is { Count: > 0 } stop) { rval["stop"] = stop.ToArray(); }
		if((!_NoEffort) && (_GetEffort(options.Reasoning?.Effort) is string effort)) { rval["reasoning_effort"] = effort; }

		if(_CreateTools(options.Tools) is object[] tools)
		{
			rval["tools"] = tools;
			if(_CreateToolChoice(options.ToolMode) is object choice) { rval["tool_choice"] = choice; }
			if(options.AllowMultipleToolCalls is bool parallel) { rval["parallel_tool_calls"] = parallel; }
		}
		if(_CreateResponseFormat(options.ResponseFormat) is object format) { rval["response_format"] = format; }

		return rval;
	}


	/// <summary>Sends a request and returns the response once its headers have been read.</summary>
	/// <param name="request">Request body.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the response; the caller disposes it.</returns>
	private async Task<HttpResponseMessage> _SendAsync(Dictionary<string, object?> request, CancellationToken cancellationToken)
	{
		HttpResponseMessage rval = await _PostAsync(request, cancellationToken).ConfigureAwait(false);
		try
		{
			if((rval.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.UnprocessableEntity) && request.ContainsKey("reasoning_effort"))
			{
				// Models without configurable reasoning reject the parameter; the effort is only a wish, so the request is repeated without it.
				// Not every provider names the parameter, so the reason of the rejection does not matter here.
				rval.Dispose();
				request.Remove("reasoning_effort");
				rval = await _PostAsync(request, cancellationToken).ConfigureAwait(false);
				if(rval.IsSuccessStatusCode) { _NoEffort = true; }
			}

			if(rval.StatusCode == HttpStatusCode.BadRequest)
			{
				_ModelRequestException error = await _ModelRequestException._ReadAsync(rval, _Secret, cancellationToken).ConfigureAwait(false);
				if((!_Azure) || (error._Parameter != "max_completion_tokens") || (error._Code is not ("unknown_parameter" or "unsupported_parameter")))
				{
					throw error;
				}

				// Older Azure deployments may explicitly reject the modern token parameter.
				rval.Dispose();
				request["max_tokens"] = request["max_completion_tokens"];
				request.Remove("max_completion_tokens");
				rval = await _PostAsync(request, cancellationToken).ConfigureAwait(false);
				if(rval.StatusCode == HttpStatusCode.BadRequest)
				{
					throw await _ModelRequestException._ReadAsync(rval, _Secret, cancellationToken).ConfigureAwait(false);
				}
			}

			await _ModelLimitException._CheckResponseAsync(rval, cancellationToken).ConfigureAwait(false);
			return rval;
		}
		catch
		{
			rval.Dispose();
			throw;
		}
	}


	/// <summary>Posts a request body.</summary>
	/// <param name="request">Request body.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the response.</returns>
	private Task<HttpResponseMessage> _PostAsync(Dictionary<string, object?> request, CancellationToken cancellationToken)
	{
		HttpRequestMessage message = new(HttpMethod.Post, "chat/completions")
		{
			Content = JsonContent.Create(request, options: _JSON)
		};
		return _Client.SendAsync(message, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the body of the last request, for tests.</summary>
	internal string? _LastRequest
	{
		get; private set;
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

		List<ChatMessage> history = messages.ToList();
		Dictionary<string, AIFunction> functions = (options?.Tools?.OfType<AIFunction>().GroupBy(m => m.Name).ToDictionary(m => m.Key, m => m.First()) ?? new Dictionary<string, AIFunction>());
		HashSet<string> declared = (options?.Tools?.OfType<AIFunctionDeclaration>().Select(m => m.Name).ToHashSet() ?? []);

		for(int round = 0; ; round++)
		{
			Dictionary<string, object?> request = _CreateRequest(history, options);
			_LastRequest = JsonSerializer.Serialize(request, _JSON);

			string responseId = Guid.NewGuid().ToString("N");
			string messageId = responseId;
			string? modelId = null;
			ChatFinishReason? finish = null;
			StringBuilder text = new();
			SortedDictionary<int, (string Id, string Name, StringBuilder Arguments)> calls = new();

			using(HttpResponseMessage response = await _SendAsync(request, cancellationToken).ConfigureAwait(false))
			{
				await foreach(JsonElement i in _ReadEventsAsync(response, cancellationToken).ConfigureAwait(false))
				{
					if(i.ValueKind != JsonValueKind.Object) { continue; }
					if(i.TryGetProperty("error", out JsonElement error) && (error.ValueKind == JsonValueKind.Object))
					{
						throw new InvalidDataException("The provider reported an error while sending the response.");
					}
					if(i.TryGetProperty("id", out JsonElement id) && (id.ValueKind == JsonValueKind.String)) { responseId = (id.GetString() ?? responseId); }
					if(i.TryGetProperty("model", out JsonElement model) && (model.ValueKind == JsonValueKind.String)) { modelId = model.GetString(); }

					List<AIContent> contents = [];
					if(i.TryGetProperty("usage", out JsonElement usage) && (usage.ValueKind == JsonValueKind.Object))
					{
						UsageDetails details = new();
						if(usage.TryGetProperty("prompt_tokens", out JsonElement input) && input.TryGetInt64(out long inputCount)) { details.InputTokenCount = inputCount; }
						if(usage.TryGetProperty("completion_tokens", out JsonElement output) && output.TryGetInt64(out long outputCount)) { details.OutputTokenCount = outputCount; }
						if(usage.TryGetProperty("total_tokens", out JsonElement total) && total.TryGetInt64(out long totalCount)) { details.TotalTokenCount = totalCount; }
						contents.Add(new UsageContent(details));
					}

					if(i.TryGetProperty("choices", out JsonElement choices) && (choices.ValueKind == JsonValueKind.Array) && (choices.GetArrayLength() > 0) &&
					   (choices[0].ValueKind == JsonValueKind.Object))
					{
						JsonElement choice = choices[0];
						if(choice.TryGetProperty("finish_reason", out JsonElement reason) && (reason.ValueKind == JsonValueKind.String))
						{
							finish = _GetFinishReason(reason.GetString());
						}

						if(choice.TryGetProperty("delta", out JsonElement delta) && (delta.ValueKind == JsonValueKind.Object))
						{
							foreach(string r in new[] { "reasoning_content", "reasoning" })
							{
								if(delta.TryGetProperty(r, out JsonElement thought) && (thought.ValueKind == JsonValueKind.String) &&
								   (thought.GetString() is { Length: > 0 } t)) { contents.Add(new TextReasoningContent(t)); }
							}
							if(delta.TryGetProperty("content", out JsonElement content) && (content.ValueKind == JsonValueKind.String) &&
							   (content.GetString() is { Length: > 0 } c))
							{
								text.Append(c);
								contents.Add(new TextContent(c));
							}
							if(delta.TryGetProperty("tool_calls", out JsonElement toolCalls) && (toolCalls.ValueKind == JsonValueKind.Array))
							{
								foreach(JsonElement n in toolCalls.EnumerateArray())
								{
									int index = ((n.TryGetProperty("index", out JsonElement x) && x.TryGetInt32(out int v)) ? v : calls.Count);
									if(!calls.TryGetValue(index, out var call)) { call = (string.Empty, string.Empty, new StringBuilder()); }
									if(n.TryGetProperty("id", out JsonElement callId) && (callId.GetString() is { Length: > 0 } cid)) { call.Id = cid; }
									if(n.TryGetProperty("function", out JsonElement function) && (function.ValueKind == JsonValueKind.Object))
									{
										if(function.TryGetProperty("name", out JsonElement name) && (name.GetString() is { Length: > 0 } nm)) { call.Name += nm; }
										if(function.TryGetProperty("arguments", out JsonElement arguments) && (arguments.ValueKind == JsonValueKind.String))
										{
											call.Arguments.Append(arguments.GetString());
										}
									}
									calls[index] = call;
								}
							}
						}
					}

					if(contents.Count > 0)
					{
						yield return new(ChatRole.Assistant, contents) { ResponseId = responseId, MessageId = messageId, ModelId = modelId };
					}
				}
			}

			if(calls.Count == 0)
			{
				yield return new(ChatRole.Assistant, (string?) null) { ResponseId = responseId, MessageId = messageId, ModelId = modelId,
																		FinishReason = (finish ?? ChatFinishReason.Stop) };
				yield break;
			}

			FunctionCallContent[] requested = calls.Values.Select(m => _CreateCall(((m.Id.Length == 0) ? Guid.NewGuid().ToString("N") : m.Id), m.Name, m.Arguments.ToString()))
														  .ToArray();
			bool external = requested.Any(m => (!functions.ContainsKey(m.Name)) && declared.Contains(m.Name));
			foreach(FunctionCallContent i in requested) { i.InformationalOnly = (!external); }

			List<AIContent> assistant = [];
			if(text.Length > 0) { assistant.Add(new TextContent(text.ToString())); }
			assistant.AddRange(requested);
			history.Add(new(ChatRole.Assistant, assistant));

			if(external)
			{
				yield return new(ChatRole.Assistant, requested.Cast<AIContent>().ToList())
				{
					ResponseId = responseId, MessageId = messageId, ModelId = modelId, FinishReason = ChatFinishReason.ToolCalls
				};
				yield break;
			}
			yield return new(ChatRole.Assistant, requested.Cast<AIContent>().ToList()) { ResponseId = responseId, MessageId = messageId, ModelId = modelId };

			if(round >= _MAX_TOOL_ROUNDS) { throw new InvalidOperationException("The model called tools too many times without answering."); }

			List<AIContent> results = [];
			foreach(FunctionCallContent i in requested)
			{
				results.Add(await _InvokeAsync(functions.GetValueOrDefault(i.Name), i, cancellationToken).ConfigureAwait(false));
			}
			history.Add(new(ChatRole.Tool, results));
			yield return new(ChatRole.Tool, results) { ResponseId = responseId, MessageId = Guid.NewGuid().ToString("N"), ModelId = modelId };
		}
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
	// [interface] IDisposable                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public void Dispose()
	{
		if(_Disposed) { return; }
		_Disposed = true;
		_Client.Dispose();
	}
}
