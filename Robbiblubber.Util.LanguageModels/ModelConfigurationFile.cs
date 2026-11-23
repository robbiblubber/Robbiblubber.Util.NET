namespace Robbiblubber.Util.LanguageModels;

using System.Security.Cryptography;



/// <summary>Represents one explicitly selected language model settings file.</summary>
public sealed class ModelConfigurationFile
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Contents observed when the file was opened, or null if absent.</summary>
	private byte[]? _Snapshot;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Opens the shared or application-specific settings file and reads its protection metadata.</summary>
	/// <param name="applicationFile">Path to the application-specific file.</param>
	/// <param name="shared">True for the shared file, false for the application-specific file.</param>
	public ModelConfigurationFile(string applicationFile, bool shared)
	{
		Path = shared ? ModelConfiguration._SharedFile : System.IO.Path.GetFullPath(applicationFile);
		_Snapshot = ModelConfiguration._Read(Path);
		IsPasswordProtected = _Snapshot != null && _ModelSettingsFile._IsPasswordProtected(_Snapshot);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the path of the selected file.</summary>
	public string Path { get; }


	/// <summary>Gets whether the selected file exists.</summary>
	public bool Exists
	{
		get { return _Snapshot != null; }
	}


	/// <summary>Gets whether a password is required to read the selected file.</summary>
	public bool IsPasswordProtected { get; private set; }



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the selected settings and determines their status without contacting the provider.</summary>
	/// <param name="applicationFile">Path to the application-specific file.</param>
	/// <param name="shared">True for the shared file, false for the application-specific file.</param>
	/// <param name="enabled">Whether the host has enabled AI.</param>
	/// <param name="password">Password for a locked file, if available.</param>
	/// <returns>Returns the status or the reason the selected configuration could not be opened.</returns>
	public static ModelConfigurationStatus GetStatus(string applicationFile, bool shared, bool enabled, string? password = null)
	{
		try
		{
			ModelConfigurationFile file = new(applicationFile, shared);
			if(!file.Exists) { return new(enabled, ModelConfigurationIssue.MISSING_FILE); }
			if(file.IsPasswordProtected && string.IsNullOrEmpty(password)) { return new(enabled, ModelConfigurationIssue.LOCKED); }
			return file.Read(password).GetStatus(enabled);
		}
		catch(Exception ex) when(ex is IOException or InvalidDataException or UnauthorizedAccessException or FormatException or CryptographicException or NotSupportedException)
		{
			return new(enabled, ModelConfigurationIssue.UNREADABLE_FILE);
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the selected configuration or returns defaults for a missing file.</summary>
	/// <param name="password">Password to decrypt the file if protected.</param>
	/// <returns>Returns an editable configuration.</returns>
	public ModelConfiguration Read(string? password = null)
	{
		return _Snapshot == null ? new() : _ModelSettingsFile._Decode(_Snapshot, password == null ? null : () => password, out _);
	}


	/// <summary>Writes only the selected file, preserving any configuration in the other scope.</summary>
	/// <param name="configuration">Configuration to persist.</param>
	/// <param name="password">Optional nonempty password.</param>
	public void Save(ModelConfiguration configuration, string? password = null)
	{
		ArgumentNullException.ThrowIfNull(configuration);
		configuration._Validate();
		if(password?.Length == 0) { throw new ArgumentException("Enter a password.", nameof(password)); }
		using FileStream guard = ModelConfiguration._Lock(Path);
		ModelConfiguration._CheckSnapshot(Path, _Snapshot);
		_Snapshot = _ModelSettingsFile._Write(Path, configuration, password);
		IsPasswordProtected = password != null;
	}
}
