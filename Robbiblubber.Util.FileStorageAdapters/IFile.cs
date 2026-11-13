namespace Robbiblubber.Util.FileStorageAdapters;



/// <summary>Classes that represent files implement this interface.</summary>
public interface IFile: IElement
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // public methods                                                                                                   //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Opens a stream to read the file.</summary>
    /// <returns>A stream for reading the file.</returns>
    public Stream Read();


    /// <summary>Opens a stream to read the file asynchronously.</summary>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>Returns a task that represents the asynchronous operation. The task result contains the stream to read the file.</returns>
    public Task<Stream> ReadAsync(CancellationToken cancellationToken = default);
}
