namespace Robbiblubber.Util.LanguageModels.Cli;



/// <summary>This exception is thrown for invalid command lines and for requests that cannot be carried out with the given input.</summary>
internal sealed class _UsageException: Exception
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="message">Message.</param>
	internal _UsageException(string message): base(message)
	{}
}
