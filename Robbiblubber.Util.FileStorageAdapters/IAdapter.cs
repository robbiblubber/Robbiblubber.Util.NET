namespace Robbiblubber.Util.FileStorageAdapters;



/// <summary>File storage adapters implement this interface.</summary>
public interface IAdapter
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // public methods                                                                                                   //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Opens a directory at the specified path.</summary>
    /// <param name="path">The path to the directory.</param>
    /// <returns>The opened directory.</returns>
    public IDirectory OpenDirectory(string path);
}
