namespace Robbiblubber.Util.LanguageModels.Cli;



/// <summary>Classes that read secrets and open browsers for llmcfg implement this interface.</summary>
internal interface _IInput
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// properties                                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if the user can be asked (the input is a terminal).</summary>
	bool IsInteractive { get; }



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// methods                                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads a secret without echo.</summary>
	/// <param name="prompt">Prompt.</param>
	/// <returns>Returns the secret, NULL if the input was cancelled.</returns>
	string? ReadSecret(string prompt);


	/// <summary>Reads a line from the standard input (e.g. a piped API key).</summary>
	/// <returns>Returns the line, NULL at the end of the input.</returns>
	string? ReadLine();


	/// <summary>Opens a URL in the browser.</summary>
	/// <param name="url">URL.</param>
	void OpenBrowser(Uri url);
}
