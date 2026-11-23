namespace Robbiblubber.Util.LanguageModels;



/// <summary>Identifies the selected language model provider profile.</summary>
public enum ModelProvider
{
	/// <summary>Uses the Ollama server profile.</summary>
	OLLAMA,

	/// <summary>Uses an OpenAI-compatible HTTP endpoint.</summary>
	OPENAI_COMPATIBLE,

	/// <summary>Uses GitHub Copilot with the user's Copilot sign-in.</summary>
	GITHUB_COPILOT
}
