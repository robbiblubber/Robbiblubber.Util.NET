namespace Robbiblubber.Util.LocalOllama;



/// <summary>This enum identifies the current step of Windows setup.</summary>
public enum OllamaSetupStage: int
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Downloading the official installer.</summary>
	DOWNLOADING = 0,


	/// <summary>Verifying the installer signature and publisher.</summary>
	VERIFYING = 1,


	/// <summary>Running the Windows installer.</summary>
	INSTALLING = 2,


	/// <summary>Starting an installed server.</summary>
	STARTING = 3,


	/// <summary>Waiting for the local API.</summary>
	WAITING_FOR_API = 4
}
