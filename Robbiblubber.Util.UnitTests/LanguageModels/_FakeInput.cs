namespace Robbiblubber.Util.UnitTests.LanguageModels;

using Robbiblubber.Util.LanguageModels.Cli;



/// <summary>This class provides secrets and lines for llmcfg tests.</summary>
internal sealed class _FakeInput: _IInput
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="interactive">Determines if the input is a terminal.</param>
	/// <param name="answers">Answers to prompts and lines, in order.</param>
	internal _FakeInput(bool interactive, params string[] answers)
	{
		IsInteractive = interactive;
		foreach(string i in answers) { Answers.Enqueue(i); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the remaining answers.</summary>
	internal Queue<string> Answers
	{
		get;
	} = new();


	/// <summary>Gets the prompts that were shown.</summary>
	internal List<string> Prompts
	{
		get;
	} = [];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] _IInput                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public bool IsInteractive
	{
		get;
	}


	/// <inheritdoc/>
	public string? ReadSecret(string prompt)
	{
		Prompts.Add(prompt);
		return (Answers.TryDequeue(out string? rval) ? rval : null);
	}


	/// <inheritdoc/>
	public string? ReadLine()
	{
		return (Answers.TryDequeue(out string? rval) ? rval : null);
	}


	/// <inheritdoc/>
	public void OpenBrowser(Uri url)
	{}
}
