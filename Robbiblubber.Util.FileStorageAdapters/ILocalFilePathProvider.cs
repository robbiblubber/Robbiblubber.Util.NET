namespace Robbiblubber.Util.FileStorageAdapters;



/// <summary>Provides direct local paths for files that are accessible through the operating system.</summary>
public interface ILocalFilePathProvider
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // public methods                                                                                                   //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Tries to get a directly accessible local path for the specified file.</summary>
    /// <param name="file">The file whose local path to get.</param>
    /// <param name="localPath">The local path if one is available; otherwise, an empty string.</param>
    /// <returns>True if the file can be accessed directly through the returned local path; otherwise, false.</returns>
    public bool TryGetLocalPath(IFile file, out string localPath);
}
