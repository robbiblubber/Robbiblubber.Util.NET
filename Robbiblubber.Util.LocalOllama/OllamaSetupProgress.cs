namespace Robbiblubber.Util.LocalOllama;



/// <summary>This class describes the current setup stage and installer download progress.</summary>
/// <param name="Stage">Current setup stage.</param>
/// <param name="BytesReceived">Number of installer bytes received.</param>
/// <param name="TotalBytes">Expected installer size in bytes, if known.</param>
public sealed record class OllamaSetupProgress(OllamaSetupStage Stage, long BytesReceived = 0, long? TotalBytes = null): IEquatable<OllamaSetupProgress>
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the current setup stage.</summary>
	public OllamaSetupStage Stage
	{
		get; init;
	} = Stage;


	/// <summary>Gets or sets the number of installer bytes received.</summary>
	public long BytesReceived
	{
		get; init;
	} = BytesReceived;


	/// <summary>Gets or sets the expected installer size in bytes, if known.</summary>
	public long? TotalBytes
	{
		get; init;
	} = TotalBytes;
}
