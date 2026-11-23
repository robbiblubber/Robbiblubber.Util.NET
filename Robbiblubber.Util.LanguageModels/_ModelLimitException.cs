namespace Robbiblubber.Util.LanguageModels;

using System.Net;
using System.Text.Json;



/// <summary>Reports a provider limit without exposing the provider's error message.</summary>
internal sealed class _ModelLimitException: HttpRequestException
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a limit error with a recognized provider code.</summary>
	/// <param name="code">Recognized provider code, or null if the reason is unknown.</param>
	private _ModelLimitException(string? code): base("The provider returned HTTP 429.", null, HttpStatusCode.TooManyRequests)
	{
		_Code = code;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Extracts a documented provider code from an error field.</summary>
	/// <param name="error">JSON error object.</param>
	/// <param name="field">Name of the field to read.</param>
	/// <returns>Returns a known code, or null for an unrecognized response.</returns>
	private static string? _ReadCode(JsonElement error, string field)
	{
		if(!error.TryGetProperty(field, out JsonElement value) || value.ValueKind != JsonValueKind.String) { return null; }

		string? code = value.GetString();
		return code switch
		{
			"credit_balance_exhausted" or "insufficient_quota" or "organization_usage_limit_exceeded" or
			"organization_spend_limit_exceeded" or "project_spend_limit_exceeded" or "api_key_spend_limit_exceeded" or
			"rate_limit_exceeded" or "slow_down" => code,
			_ => null
		};
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the recognized provider code, or null if the reason is unknown.</summary>
	internal string? _Code { get; }



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Checks an API response and extracts a limit code when available.</summary>
	/// <param name="response">HTTP response with buffered content.</param>
	/// <param name="token">Cancellation token.</param>
	/// <returns>Returns a task that completes if the response is successful.</returns>
	internal static async Task _CheckResponseAsync(HttpResponseMessage response, CancellationToken token)
	{
		if(response.StatusCode != HttpStatusCode.TooManyRequests)
		{
			response.EnsureSuccessStatusCode();
			return;
		}

		string? code = null;
		try
		{
			using JsonDocument doc = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(token).ConfigureAwait(false));
			if(doc.RootElement.ValueKind == JsonValueKind.Object && doc.RootElement.TryGetProperty("error", out JsonElement error) &&
			   error.ValueKind == JsonValueKind.Object)
			{
				code = _ReadCode(error, "code") ?? _ReadCode(error, "type");
			}
		}
		catch(JsonException) {}
		throw new _ModelLimitException(code);
	}
}
