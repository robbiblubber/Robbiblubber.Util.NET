namespace Robbiblubber.Util.LanguageModels;

using System.Net;
using System.Text.Json;



/// <summary>Reports a rejected chat request with structured provider diagnostics.</summary>
internal sealed class _ModelRequestException: HttpRequestException
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates an error for an HTTP 400 response.</summary>
	/// <param name="code">Provider error code.</param>
	/// <param name="parameter">Rejected request parameter.</param>
	private _ModelRequestException(string? code, string? parameter)
		: base("The provider rejected the request (HTTP 400).", null, HttpStatusCode.BadRequest)
	{
		_Code = code;
		_Parameter = parameter;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads a diagnostic identifier without displaying arbitrary provider text or credentials.</summary>
	/// <param name="error">JSON error object.</param>
	/// <param name="field">Field to read.</param>
	/// <param name="secret">API key used for the request.</param>
	/// <returns>Returns a short identifier or null.</returns>
	private static string? _ReadIdentifier(JsonElement error, string field, string secret)
	{
		if(!error.TryGetProperty(field, out JsonElement value) || value.ValueKind != JsonValueKind.String) { return null; }

		string? text = value.GetString();
		if(text is not { Length: > 0 and <= 80 } ||
		   !text.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-' or '.') ||
		   (secret.Length > 0 && text.Contains(secret, StringComparison.Ordinal)))
		{
			return null;
		}
		return text;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the provider error code, if supplied.</summary>
	internal string? _Code { get; }


	/// <summary>Gets the rejected request parameter, if supplied.</summary>
	internal string? _Parameter { get; }



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads a buffered bad-request response without showing its raw body.</summary>
	/// <param name="response">HTTP 400 response.</param>
	/// <param name="secret">API key used for the request.</param>
	/// <param name="token">Cancellation token.</param>
	/// <returns>Returns the provider rejection.</returns>
	internal static async Task<_ModelRequestException> _ReadAsync(HttpResponseMessage response, string secret, CancellationToken token)
	{
		try
		{
			using JsonDocument doc = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(token).ConfigureAwait(false));
			if(doc.RootElement.ValueKind == JsonValueKind.Object && doc.RootElement.TryGetProperty("error", out JsonElement error) &&
			   error.ValueKind == JsonValueKind.Object)
			{
				return new _ModelRequestException(_ReadIdentifier(error, "code", secret) ?? _ReadIdentifier(error, "type", secret),
												  _ReadIdentifier(error, "param", secret));
			}
		}
		catch(JsonException) {}
		return new _ModelRequestException(null, null);
	}
}
