namespace Robbiblubber.Util.LanguageModels;



/// <summary>Identifies what prevents a model configuration from being used.</summary>
public enum ModelConfigurationIssue
{
	/// <summary>The required settings are present.</summary>
	NONE,

	/// <summary>The selected file does not exist.</summary>
	MISSING_FILE,

	/// <summary>A password is needed to read the selected file.</summary>
	LOCKED,

	/// <summary>The selected file could not be read, decoded or unlocked.</summary>
	UNREADABLE_FILE,

	/// <summary>The configured base address is invalid.</summary>
	INVALID_BASE_URL,

	/// <summary>No model ID was selected.</summary>
	MISSING_MODEL,

	/// <summary>The known provider requires an API key.</summary>
	MISSING_API_KEY,

	/// <summary>The saved Windows credential cannot be read in the current environment.</summary>
	UNAVAILABLE_API_KEY,

	/// <summary>The API key cannot be used in an authentication header.</summary>
	INVALID_API_KEY
}
