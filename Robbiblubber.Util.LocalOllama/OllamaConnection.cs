namespace Robbiblubber.Util.LocalOllama;



/// <summary>This class represents a local endpoint that returned a valid Ollama model list.</summary>
public sealed class OllamaConnection
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="baseAddress">Local HTTP server root.</param>
	/// <param name="models">Model names returned by the server.</param>
	internal OllamaConnection(Uri baseAddress, List<string> models)
	{
		BaseAddress = baseAddress;
		OpenAiBaseAddress = new Uri(baseAddress, "v1/");
		Models = models.AsReadOnly();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the root address for native Ollama requests.</summary>
	public Uri BaseAddress
	{
		get;
	}


	/// <summary>Gets the OpenAI-compatible base address, including the trailing <c>v1/</c>.</summary>
	public Uri OpenAiBaseAddress
	{
		get;
	}


	/// <summary>Gets the model names reported at connection time. The list may be empty.</summary>
	public IReadOnlyList<string> Models
	{
		get;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates an HTTP client for the selected API.</summary>
	/// <param name="openAiCompatible">Use the OpenAI-compatible base address for relative requests.</param>
	/// <returns>Returns a client owned by the caller.</returns>
	public HttpClient CreateHttpClient(bool openAiCompatible = false)
	{
		return new HttpClient(new HttpClientHandler { UseProxy = false, AllowAutoRedirect = false })
		{
			BaseAddress = openAiCompatible ? OpenAiBaseAddress : BaseAddress
		};
	}
}
