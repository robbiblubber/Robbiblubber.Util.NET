namespace Robbiblubber.Util.LanguageModels;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;



/// <summary>Tests the configured chat endpoint with a fixed prompt.</summary>
internal static class _ModelTest
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a fixed test message with the provider's output token parameter.</summary>
	/// <param name="configuration">Model and provider to test.</param>
	/// <returns>Returns the body for the chat request.</returns>
	private static Dictionary<string, object> _CreateRequest(ModelConfiguration configuration)
	{
		string model = configuration.UseOllama ? configuration.OllamaModel : configuration.ApiModel;
		ArgumentException.ThrowIfNullOrWhiteSpace(model);
		bool modern = !configuration.UseOllama && (_IsOpenAI(configuration.ApiAddress) || _IsAzureOpenAI(configuration.ApiAddress));
		return new Dictionary<string, object>()
		{
			["model"] = model,
			["messages"] = new[] { new { role = "user", content = "Reply with only the word OK." } },
			[modern ? "max_completion_tokens" : "max_tokens"] = 128
		};
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Recognizes the public OpenAI API independently of the configured path.</summary>
	/// <param name="value">Configured API address.</param>
	/// <returns>Returns true if the address names the public OpenAI API.</returns>
	internal static bool _IsOpenAI(string value)
	{
		return Uri.TryCreate(value, UriKind.Absolute, out Uri? address) &&
			   string.Equals(address.IdnHost.TrimEnd('.'), "api.openai.com", StringComparison.OrdinalIgnoreCase);
	}


	/// <summary>Recognizes Microsoft-hosted Azure OpenAI and Foundry endpoints.</summary>
	/// <param name="value">Configured API address.</param>
	/// <returns>Returns true if the address names a supported Azure endpoint.</returns>
	internal static bool _IsAzureOpenAI(string value)
	{
		if(!Uri.TryCreate(value, UriKind.Absolute, out Uri? address) || address.Scheme != Uri.UriSchemeHttps) { return false; }

		string host = address.IdnHost.TrimEnd('.');
		return host.EndsWith(".openai.azure.com", StringComparison.OrdinalIgnoreCase) ||
			   host.EndsWith(".services.ai.azure.com", StringComparison.OrdinalIgnoreCase);
	}


	/// <summary>Sends the test request and checks the status before parsing a chat reply.</summary>
	/// <param name="client">Client for the configured provider.</param>
	/// <param name="configuration">Model and provider to test.</param>
	/// <param name="token">Cancellation token.</param>
	/// <returns>Returns the buffered chat reply for the caller to dispose.</returns>
	internal static async Task<HttpResponseMessage> _SendAsync(HttpClient client, ModelConfiguration configuration, CancellationToken token)
	{
		Dictionary<string, object> request = _CreateRequest(configuration);
		string secret = configuration.UseOllama ? string.Empty : configuration.ApiKey;
		bool azure = !configuration.UseOllama && _IsAzureOpenAI(configuration.ApiAddress);

		HttpResponseMessage response = await client.PostAsJsonAsync("chat/completions", request, token).ConfigureAwait(false);
		try
		{
			if(response.StatusCode == HttpStatusCode.BadRequest)
			{
				_ModelRequestException error = await _ModelRequestException._ReadAsync(response, secret, token).ConfigureAwait(false);
				if(!azure || error._Parameter != "max_completion_tokens" ||
				   error._Code is not ("unknown_parameter" or "unsupported_parameter"))
				{
					throw error;
				}

				// Older Azure deployments may explicitly reject the modern token parameter.
				response.Dispose();
				request["max_tokens"] = request["max_completion_tokens"];
				request.Remove("max_completion_tokens");
				response = await client.PostAsJsonAsync("chat/completions", request, token).ConfigureAwait(false);
				if(response.StatusCode == HttpStatusCode.BadRequest)
				{
					throw await _ModelRequestException._ReadAsync(response, secret, token).ConfigureAwait(false);
				}
			}

			await _ModelLimitException._CheckResponseAsync(response, token).ConfigureAwait(false);
			return response;
		}
		catch
		{
			response.Dispose();
			throw;
		}
	}


	/// <summary>Sends a short chat request without using any application or document data.</summary>
	/// <param name="configuration">Model and provider to test.</param>
	/// <param name="token">Cancellation token.</param>
	/// <returns>Returns true if the model responded with text, false for a completion without text.</returns>
	/// <exception cref="InvalidDataException">Thrown if the response is not a chat completion.</exception>
	internal static async Task<bool> _RunAsync(ModelConfiguration configuration, CancellationToken token)
	{
		using HttpClient client = configuration.CreateHttpClient();
		client.Timeout = TimeSpan.FromSeconds(90);
		client.MaxResponseContentBufferSize = 1024 * 1024;
		using HttpResponseMessage response = await _SendAsync(client, configuration, token).ConfigureAwait(false);

		using JsonDocument doc = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(token).ConfigureAwait(false));
		JsonElement root = doc.RootElement;
		if(root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("choices", out JsonElement choices) ||
		   choices.ValueKind != JsonValueKind.Array || choices.GetArrayLength() == 0 || choices[0].ValueKind != JsonValueKind.Object ||
		   !choices[0].TryGetProperty("message", out JsonElement message) || message.ValueKind != JsonValueKind.Object ||
		   !message.TryGetProperty("role", out JsonElement role) || role.ValueKind != JsonValueKind.String || role.GetString() != "assistant")
		{
			throw new InvalidDataException("Expected a chat completion with an assistant message.");
		}
		return message.TryGetProperty("content", out JsonElement content) && content.ValueKind == JsonValueKind.String &&
			   !string.IsNullOrWhiteSpace(content.GetString());
	}
}
