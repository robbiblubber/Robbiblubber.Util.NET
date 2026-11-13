namespace Robbiblubber.Util.FileStorageAdapters.Base;

using Robbiblubber.Util.FileStorageAdapters.Internal;



/// <summary>This class provides a base implementation of a file.</summary>
public abstract class FileBase: ElementBase, IFile, IElement
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // constructors                                                                                                     //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Creates a new instance of this class.</summary>
    protected FileBase()
    {}



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // [override] ElementBase                                                                                           //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Copies the element to the specified directory asynchronously.</summary>
    /// <param name="dir">The directory to copy the element to.</param>
    /// <param name="name">The name to give the element in the directory.</param>
    /// <param name="overwrite">Whether to overwrite the element if it already exists in the directory.</param>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>Returns a task that represents the asynchronous operation.</returns>
    public override async Task<IElement> CopyToAsync(IDirectory dir, string name, bool overwrite = false, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(dir);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        if(await _IsSameDestinationAsync(dir, name, cancellationToken).ConfigureAwait(false)) { throw new InvalidOperationException("Cannot copy a file onto itself."); }

        await using Stream source = await ReadAsync(cancellationToken).ConfigureAwait(false);

        return await dir.CreateFileAsync(name, source, overwrite, cancellationToken).ConfigureAwait(false);
    }


    /// <summary>Uploads the element from the specified local path asynchronously.</summary>
    /// <param name="localPath">The local path to upload the element from.</param>
    /// <param name="overwrite">Whether to overwrite the element if it already exists at the destination.</param>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>Returns a task that represents the asynchronous operation.</returns>
    public override async Task UploadAsync(string localPath, bool overwrite = false, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(localPath);

        IDirectory parent = Parent ?? throw new InvalidOperationException("The file does not have a parent directory.");
        await parent.UploadFileAsync(Name, localPath, overwrite, cancellationToken).ConfigureAwait(false);
    }


    /// <summary>Downloads the element to the specified local path asynchronously.</summary>
    /// <param name="localPath">The local path to download the element to.</param>
    /// <param name="overwrite">Whether to overwrite the element if it already exists at the destination.</param>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>Returns a task that represents the asynchronous operation.</returns>
    /// <remarks>The destination is published only after reading and staging have completed. A failed or cancelled transfer does not truncate an existing destination.</remarks>
    public override async Task DownloadAsync(string localPath, bool overwrite = false, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(localPath);
        cancellationToken.ThrowIfCancellationRequested();

        string fullPath = System.IO.Path.GetFullPath(localPath);
        string? directory = System.IO.Path.GetDirectoryName(fullPath);

        if(!string.IsNullOrEmpty(directory)) { System.IO.Directory.CreateDirectory(directory); }

        await _LocalFileWriter._WriteAsync(fullPath, async (destination, token) =>
            {
                await using Stream source = await ReadAsync(token).ConfigureAwait(false);
                await source.CopyToAsync(destination, token).ConfigureAwait(false);
            }, overwrite, cancellationToken).ConfigureAwait(false);
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // [interface] IFile                                                                                                //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Opens a stream to read the file.</summary>
    /// <returns>A stream for reading the file.</returns>
    public virtual Stream Read()
    {
        return ReadAsync().GetAwaiter().GetResult();
    }


    /// <summary>Opens a stream to read the file asynchronously.</summary>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>Returns a task that represents the asynchronous operation. The task result contains the stream to read the file.</returns>
    public abstract Task<Stream> ReadAsync(CancellationToken cancellationToken = default);
}
