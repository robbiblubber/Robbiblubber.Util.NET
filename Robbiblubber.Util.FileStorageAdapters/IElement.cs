namespace Robbiblubber.Util.FileStorageAdapters;



/// <summary>Classes that represent elements implement this interface.</summary>
public interface IElement
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // public properties                                                                                                //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Gets the name of the element.</summary>
    public string Name { get; }


    /// <summary>Gets the size of the element.</summary>
    public long Size { get; }


    /// <summary>Gets the parent directory of the element.</summary>
    public IDirectory? Parent { get; }


    /// <summary>Gets the path of the element.</summary>
    string Path { get; }


    /// <summary>Gets the creation date of the element.</summary>
    public DateTimeOffset? CreatedAt { get; }


    /// <summary>Gets the last modified date of the element.</summary>
    public DateTimeOffset? ModifiedAt { get; }


    /// <summary>Gets the content type of the element.</summary>
    string? ContentType { get; }


    /// <summary>Gets the ETag of the element.</summary>
    string? ETag { get; }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // public methods                                                                                                   //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Deletes the element.</summary>
    public void Delete();


    /// <summary>Deletes the element asynchronously.</summary>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>Returns a task that represents the asynchronous operation.</returns>
    public Task DeleteAsync(CancellationToken cancellationToken = default);


    /// <summary>Moves the element to the specified path.</summary>
    /// <param name="path">The path to move the element to.</param>
    /// <param name="overwrite">Whether to overwrite the element if it already exists at the destination.</param>
    /// <returns>The element at the destination after the move.</returns>
    public IElement MoveTo(string path, bool overwrite = false);


    /// <summary>Moves the element to the specified path asynchronously.</summary>
    /// <param name="path">The path to move the element to.</param>
    /// <param name="overwrite">Whether to overwrite the element if it already exists at the destination.</param>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>Returns a task that represents the asynchronous operation.</returns>
    public Task<IElement> MoveToAsync(string path, bool overwrite = false, CancellationToken cancellationToken = default);


    /// <summary>Moves the element to the specified directory.</summary>
    /// <param name="dir">The directory to move the element to.</param>
    /// <param name="overwrite">Whether to overwrite the element if it already exists in the directory.</param>
    /// <returns>The element at the destination after the move.</returns>
    public IElement MoveTo(IDirectory dir, bool overwrite = false);


    /// <summary>Moves the element to the specified directory asynchronously.</summary>
    /// <param name="dir">The directory to move the element to.</param>
    /// <param name="overwrite">Whether to overwrite the element if it already exists in the directory.</param>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>Returns a task that represents the asynchronous operation.</returns>
    public Task<IElement> MoveToAsync(IDirectory dir, bool overwrite = false, CancellationToken cancellationToken = default);


    /// <summary>Moves the element to the specified directory.</summary>
    /// <param name="dir">The directory to move the element to.</param>
    /// <param name="name">The name to give the element in the directory.</param>
    /// <param name="overwrite">Whether to overwrite the element if it already exists in the directory.</param>
    /// <returns>The element at the destination after the move.</returns>
    public IElement MoveTo(IDirectory dir, string name, bool overwrite = false);


    /// <summary>Moves the element to the specified directory asynchronously.</summary>
    /// <param name="dir">The directory to move the element to.</param>
    /// <param name="name">The name to give the element in the directory.</param>
    /// <param name="overwrite">Whether to overwrite the element if it already exists in the directory.</param>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>Returns a task that represents the asynchronous operation.</returns>
    public Task<IElement> MoveToAsync(IDirectory dir, string name, bool overwrite = false, CancellationToken cancellationToken = default);


    /// <summary>Copies the element to the specified path.</summary>
    /// <param name="path">The path to copy the element to.</param>
    /// <param name="overwrite">Whether to overwrite the element if it already exists at the destination.</param>
    /// <returns>The copied element at the destination.</returns>
    public IElement CopyTo(string path, bool overwrite = false);


    /// <summary>Copies the element to the specified path asynchronously.</summary>
    /// <param name="path">The path to copy the element to.</param>
    /// <param name="overwrite">Whether to overwrite the element if it already exists at the destination.</param>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>Returns a task that represents the asynchronous operation.</returns>
    public Task<IElement> CopyToAsync(string path, bool overwrite = false, CancellationToken cancellationToken = default);


    /// <summary>Copies the element to the specified directory.</summary>
    /// <param name="dir">The directory to copy the element to.</param>
    /// <param name="overwrite">Whether to overwrite the element if it already exists in the directory.</param>
    /// <returns>The copied element at the destination.</returns>
    public IElement CopyTo(IDirectory dir, bool overwrite = false);


    /// <summary>Copies the element to the specified directory asynchronously.</summary>
    /// <param name="dir">The directory to copy the element to.</param>
    /// <param name="overwrite">Whether to overwrite the element if it already exists in the directory.</param>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>Returns a task that represents the asynchronous operation.</returns>
    public Task<IElement> CopyToAsync(IDirectory dir, bool overwrite = false, CancellationToken cancellationToken = default);


    /// <summary>Copies the element to the specified directory.</summary>
    /// <param name="dir">The directory to copy the element to.</param>
    /// <param name="name">The name to give the element in the directory.</param>
    /// <param name="overwrite">Whether to overwrite the element if it already exists in the directory.</param>
    /// <returns>The copied element at the destination.</returns>
    public IElement CopyTo(IDirectory dir, string name, bool overwrite = false);


    /// <summary>Copies the element to the specified directory asynchronously.</summary>
    /// <param name="dir">The directory to copy the element to.</param>
    /// <param name="name">The name to give the element in the directory.</param>
    /// <param name="overwrite">Whether to overwrite the element if it already exists in the directory.</param>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>Returns a task that represents the asynchronous operation.</returns>
    public Task<IElement> CopyToAsync(IDirectory dir, string name, bool overwrite = false, CancellationToken cancellationToken = default);


    /// <summary>Uploads the element from the specified local path.</summary>
    /// <param name="localPath">The local path to upload the element from.</param>
    /// <param name="overwrite">Whether to overwrite the element if it already exists at the destination.</param>
    public void Upload(string localPath, bool overwrite = false);


    /// <summary>Uploads the element from the specified local path asynchronously.</summary>
    /// <param name="localPath">The local path to upload the element from.</param>
    /// <param name="overwrite">Whether to overwrite the element if it already exists at the destination.</param>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>Returns a task that represents the asynchronous operation.</returns>
    public Task UploadAsync(string localPath, bool overwrite = false, CancellationToken cancellationToken = default);


    /// <summary>Downloads the element to the specified local path.</summary>
    /// <param name="localPath">The local path to download the element to.</param>
    /// <param name="overwrite">Whether to overwrite the element if it already exists at the destination.</param>
    public void Download(string localPath, bool overwrite = false);


    /// <summary>Downloads the element to the specified local path asynchronously.</summary>
    /// <param name="localPath">The local path to download the element to.</param>
    /// <param name="overwrite">Whether to overwrite the element if it already exists at the destination.</param>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>Returns a task that represents the asynchronous operation.</returns>
    public Task DownloadAsync(string localPath, bool overwrite = false, CancellationToken cancellationToken = default);
}
