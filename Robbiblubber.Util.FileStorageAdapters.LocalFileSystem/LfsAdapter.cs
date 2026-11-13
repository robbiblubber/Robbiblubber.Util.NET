namespace Robbiblubber.Util.FileStorageAdapters.LocalFileSystem;



/// <summary>This class provides an adapter for the local file system.</summary>
public sealed class LfsAdapter: IAdapter, ILocalFilePathProvider
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // constructors                                                                                                     //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Creates a new instance of this class.</summary>
    public LfsAdapter()
    {}



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // public static methods                                                                                            //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Opens a directory at the specified path.</summary>
    /// <param name="path">The absolute or relative path.</param>
    /// <returns>The opened directory.</returns>
    public static IDirectory Open(string path)
    {
        return new LfsDirectory(path);
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // [interface] IAdapter                                                                                             //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Opens a directory at the specified path.</summary>
    /// <param name="path">The path to the directory.</param>
    /// <returns>The opened directory.</returns>
    public IDirectory OpenDirectory(string path)
    {
        return Open(path);
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // [interface] ILocalFilePathProvider                                                                               //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <inheritdoc />
    public bool TryGetLocalPath(IFile file, out string localPath)
    {
        ArgumentNullException.ThrowIfNull(file);

        if(file is LfsFile)
        {
            localPath = System.IO.Path.GetFullPath(file.Path);
            return true;
        }

        localPath = string.Empty;
        return false;
    }
}
