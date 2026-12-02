namespace Robbiblubber.Util.LanguageModels;

using Microsoft.Extensions.AI;



/// <summary>Describes the effective configuration for a host application.</summary>
/// <remarks>The properties do not expose credentials. Checking the status does not contact the provider.</remarks>
public sealed class ModelConfigurationStatus
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Snapshot from which a configured client can be created.</summary>
	private readonly ModelConfiguration? _Configuration;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a status for the selected configuration.</summary>
	/// <param name="enabled">Whether the host has enabled AI.</param>
	/// <param name="issue">Configuration problem, if any.</param>
	/// <param name="baseUrl">Effective provider base address.</param>
	/// <param name="model">Provider's model identifier.</param>
	/// <param name="configuration">Snapshot with credentials for client creation.</param>
	/// <param name="apiType">Protocol for a provider that does not use a base address.</param>
	internal ModelConfigurationStatus(bool enabled, ModelConfigurationIssue issue, Uri? baseUrl = null, string? model = null,
									  ModelConfiguration? configuration = null, ModelApiType? apiType = null)
	{
		Enabled = enabled;
		Issue = issue;
		BaseUrl = baseUrl;
		Model = model;
		ApiType = apiType ?? (baseUrl == null ? null : ModelApiType.OPENAI_COMPATIBLE);
		_Configuration = configuration;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets whether the host has enabled AI.</summary>
	public bool Enabled { get; }


	/// <summary>Gets whether the required settings are present, independently of <see cref="Enabled"/>.</summary>
	public bool IsConfigured => Issue == ModelConfigurationIssue.NONE;


	/// <summary>Gets the reason the configuration is incomplete, if any.</summary>
	public ModelConfigurationIssue Issue { get; }


	/// <summary>Gets the inference protocol, or null when it could not be determined.</summary>
	public ModelApiType? ApiType { get; }


	/// <summary>Gets the effective base address, including any API path.</summary>
	public Uri? BaseUrl { get; }


	/// <summary>Gets the model ID or deployment name expected by the provider.</summary>
	public string? Model { get; }



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a caller-owned HTTP client with the configured base address and authentication.</summary>
	/// <returns>Returns a client for making model requests.</returns>
	/// <exception cref="InvalidOperationException">AI is disabled, incomplete, or configured for GitHub Copilot.</exception>
	public HttpClient CreateHttpClient()
	{
		if(Enabled && IsConfigured && ApiType == ModelApiType.GITHUB_COPILOT)
		{
			throw new InvalidOperationException("GitHub Copilot uses the Copilot SDK.");
		}
		if(!Enabled || _Configuration == null) { throw new InvalidOperationException("AI must be enabled and configured."); }
		return _Configuration.CreateHttpClient();
	}


	/// <summary>Creates a caller-owned chat client for the configured model.</summary>
	/// <returns>Returns a chat client; see <see cref="ModelConfiguration.CreateChatClient"/>.</returns>
	/// <exception cref="InvalidOperationException">AI is disabled or incomplete.</exception>
	public IChatClient CreateChatClient()
	{
		if(!Enabled || (!IsConfigured) || _Configuration == null) { throw new InvalidOperationException("AI must be enabled and configured."); }
		return _Configuration.CreateChatClient();
	}
}
