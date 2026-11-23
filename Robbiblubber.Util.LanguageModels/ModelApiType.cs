namespace Robbiblubber.Util.LanguageModels;



/// <summary>Identifies the protocol used to send model requests.</summary>
public enum ModelApiType
{
	/// <summary>Uses the OpenAI-compatible chat completions API.</summary>
	OPENAI_COMPATIBLE,

	/// <summary>Uses the GitHub Copilot SDK.</summary>
	GITHUB_COPILOT
}
