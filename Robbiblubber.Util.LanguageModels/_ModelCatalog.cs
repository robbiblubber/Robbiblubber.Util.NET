namespace Robbiblubber.Util.LanguageModels;

using System.Net.Http.Json;
using System.Text.Json;

using Robbiblubber.Util.LocalOllama;



/// <summary>This class retrieves provider model IDs and downloads explicitly requested local models.</summary>
internal static class _ModelCatalog
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Combines installed models, local Ollama recommendations and built-in downloadable models.</summary>
	/// <param name="installed">Model IDs reported by the local inventory.</param>
	/// <param name="recommendations">Downloadable model IDs recommended by the local server.</param>
	/// <returns>Returns installed IDs first, followed by unique downloadable choices.</returns>
	internal static string[] _Choices(IEnumerable<string> installed, IEnumerable<string> recommendations)
	{
		string[] defaults = ["gemma3:4b", "gemma3:1b", "qwen3:4b", "qwen3:8b"];
		return installed.Concat(recommendations).Concat(defaults).DistinctBy(_ModelKey, StringComparer.OrdinalIgnoreCase).ToArray();
	}


	/// <summary>Resolves the implicit latest tag for inventory comparisons.</summary>
	/// <param name="model">Ollama model ID.</param>
	/// <returns>Returns a model key with an explicit tag.</returns>
	internal static string _ModelKey(string model)
	{
		return model.LastIndexOf(':') > model.LastIndexOf('/') ? model : model + ":latest";
	}


	/// <summary>Reads optional local recommendations from Ollama versions that provide them.</summary>
	/// <param name="connection">Verified local connection.</param>
	/// <param name="token">Cancellation token.</param>
	/// <returns>Returns local download candidates, or an empty list when recommendations are unavailable.</returns>
	internal static async Task<string[]> _RecommendationsAsync(OllamaConnection connection, CancellationToken token)
	{
		using HttpClient client = connection.CreateHttpClient();
		client.Timeout = TimeSpan.FromSeconds(2);
		client.MaxResponseContentBufferSize = 1024 * 1024;
		try
		{
			using HttpResponseMessage response = await client.GetAsync("api/experimental/model-recommendations", token).ConfigureAwait(false);
			if(!response.IsSuccessStatusCode) { return []; }

			using JsonDocument json = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(token).ConfigureAwait(false));
			if(json.RootElement.ValueKind != JsonValueKind.Object ||
			   !json.RootElement.TryGetProperty("recommendations", out JsonElement rows) || rows.ValueKind != JsonValueKind.Array) { return []; }

			List<string> names = new();
			foreach(JsonElement row in rows.EnumerateArray())
			{
				if(row.ValueKind != JsonValueKind.Object || !row.TryGetProperty("model", out JsonElement id) ||
				   id.ValueKind != JsonValueKind.String) { continue; }
				string model = id.GetString()!.Trim();
				if(model.Length == 0 || model.EndsWith(":cloud", StringComparison.OrdinalIgnoreCase) ||
				   model.EndsWith("-cloud", StringComparison.OrdinalIgnoreCase) ||
				   (row.TryGetProperty("required_plan", out JsonElement plan) && !string.IsNullOrWhiteSpace(plan.ToString()))) { continue; }
				names.Add(model);
			}
			return names.ToArray();
		}
		catch(HttpRequestException) { token.ThrowIfCancellationRequested(); return []; }
		catch(JsonException) { return []; }
		catch(OperationCanceledException) when(!token.IsCancellationRequested) { return []; }
	}


	/// <summary>Queries the provider model catalog without sending an inference request.</summary>
	/// <param name="configuration">Active provider settings.</param>
	/// <param name="token">Cancellation token.</param>
	/// <returns>Returns model IDs offered by the server.</returns>
	internal static async Task<IReadOnlyList<string>> _ListAsync(ModelConfiguration configuration, CancellationToken token)
	{
		using HttpClient client = configuration.UseOllama ? configuration._CreateOllamaClient() : configuration.CreateHttpClient();
		client.Timeout = TimeSpan.FromSeconds(20);
		client.MaxResponseContentBufferSize = 8 * 1024 * 1024;
		using HttpResponseMessage response = await client.GetAsync(configuration.UseOllama ? "api/tags" : "models", token).ConfigureAwait(false);
		await _ModelLimitException._CheckResponseAsync(response, token).ConfigureAwait(false);
		using JsonDocument list = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(token).ConfigureAwait(false));
		return list.RootElement.GetProperty(configuration.UseOllama ? "models" : "data").EnumerateArray()
			.Select(m => m.GetProperty(configuration.UseOllama ? "name" : "id").GetString())
			.OfType<string>()
			.Where(m => m.Length > 0)
			.Distinct(StringComparer.Ordinal)
			.Order(StringComparer.Ordinal)
			.ToArray();
	}


	/// <summary>Downloads the model unless it is already installed.</summary>
	/// <param name="connection">Connection with a fresh inventory.</param>
	/// <param name="model">Selected model ID.</param>
	/// <param name="progress">Observer for download progress.</param>
	/// <param name="token">Cancellation token.</param>
	/// <returns>Returns a task that completes when the model is installed.</returns>
	internal static async Task _EnsureInstalledAsync(OllamaConnection connection, string model,
														   IProgress<string> progress, CancellationToken token)
	{
		token.ThrowIfCancellationRequested();
		if(connection.Models.Select(_ModelKey).Contains(_ModelKey(model), StringComparer.OrdinalIgnoreCase)) { return; }

		await _PullAsync(connection, model, progress, token).ConfigureAwait(false);
	}


	/// <summary>Pulls a model through the native local API.</summary>
	/// <param name="connection">Verified Ollama connection.</param>
	/// <param name="model">Model name and optional tag.</param>
	/// <param name="progress">Observer for status and current layer size.</param>
	/// <param name="token">Cancellation token.</param>
	/// <returns>Returns a task that completes on the final success event.</returns>
	internal static async Task _PullAsync(OllamaConnection connection, string model, IProgress<string> progress, CancellationToken token)
	{
		using HttpClient client = connection.CreateHttpClient();
		using HttpRequestMessage request = new(HttpMethod.Post, "api/pull") { Content = JsonContent.Create(new { model, stream = true }) };
		using HttpResponseMessage response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false);
		response.EnsureSuccessStatusCode();
		using Stream stream = await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
		using StreamReader reader = new(stream);
		string? line;
		while((line = await reader.ReadLineAsync(token).ConfigureAwait(false)) != null)
		{
			if(string.IsNullOrWhiteSpace(line)) { continue; }
			using JsonDocument item = JsonDocument.Parse(line);
			JsonElement root = item.RootElement;
			if(root.TryGetProperty("error", out JsonElement error)) { throw new IOException(error.GetString()); }
			string status = root.GetProperty("status").GetString() ?? string.Empty;
			if(status == "success") { return; }
			if(root.TryGetProperty("completed", out JsonElement done) && root.TryGetProperty("total", out JsonElement total))
			{
				status += $" ({done.GetInt64() / 1048576} / {total.GetInt64() / 1048576} MiB)";
			}
			progress.Report(status);
		}
		throw new EndOfStreamException("Ollama closed the download before reporting success.");
	}
}
