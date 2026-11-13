namespace Robbiblubber.Util.FileStorageAdapters;



/// <summary>Classes that represent directories implement this interface.</summary>
public interface IDirectory: IElement
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // public properties                                                                                                //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Gets the directories contained within this directory.</summary>
    public IDirectory[] Directories { get; }


    /// <summary>Gets the files contained within this directory.</summary>
    public IFile[] Files { get; }


    /// <summary>Gets the elements contained within this directory.</summary>
    public IElement[] Elements { get; }


    /// <summary>Gets the names of the directories contained within this directory.</summary>
    public string[] DirectoryNames { get; }


    /// <summary>Gets the names of the files contained within this directory.</summary>
    public string[] FileNames { get; }


    /// <summary>Gets the names of the elements contained within this directory.</summary>
    public string[] ElementNames { get; }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // public methods                                                                                                   //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Gets the directories contained within this directory.</summary>
    /// <returns>Returns a list of directories that match the filter.</returns>
    public IReadOnlyList<IDirectory> GetDirectories();


    /// <summary>Gets the directories contained within this directory.</summary>
    /// <param name="filter">A filter to apply to the directory names.</param>
    /// <returns>Returns a list of directories that match the filter.</returns>
    public IReadOnlyList<IDirectory> GetDirectories(string filter);


    /// <summary>Gets the directories contained within this directory asynchronously.</summary>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>Returns a task that represents the asynchronous operation.</returns>
    public Task<IReadOnlyList<IDirectory>> GetDirectoriesAsync(CancellationToken cancellationToken = default);


    /// <summary>Gets the directories contained within this directory asynchronously.</summary>
    /// <param name="filter">A filter to apply to the directory names.</param>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>Returns a task that represents the asynchronous operation.</returns>
    public Task<IReadOnlyList<IDirectory>> GetDirectoriesAsync(string filter, CancellationToken cancellationToken = default);


    /// <summary>Gets the files contained within this directory.</summary>
    /// <returns>Returns a list of files that match the filter.</returns>
    public IReadOnlyList<IFile> GetFiles();


    /// <summary>Gets the files contained within this directory.</summary>
    /// <param name="filter">A filter to apply to the file names.</param>
    /// <returns>Returns a list of files that match the filter.</returns>
    public IReadOnlyList<IFile> GetFiles(string filter);


    /// <summary>Gets the files contained within this directory asynchronously.</summary>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>Returns a task that represents the asynchronous operation.</returns>
    public Task<IReadOnlyList<IFile>> GetFilesAsync(CancellationToken cancellationToken = default);


    /// <summary>Gets the files contained within this directory asynchronously.</summary>
    /// <param name="filter">A filter to apply to the file names.</param>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>Returns a task that represents the asynchronous operation.</returns>
    public Task<IReadOnlyList<IFile>> GetFilesAsync(string filter, CancellationToken cancellationToken = default);


    /// <summary>Gets the elements contained within this directory.</summary>
    /// <returns>Returns a list of elements that match the filter.</returns>
    public IReadOnlyList<IElement> GetElements();


    /// <summary>Gets the elements contained within this directory.</summary>
    /// <param name="filter">A filter to apply to the element names.</param>
    /// <returns>Returns a list of elements that match the filter.</returns>
    public IReadOnlyList<IElement> GetElements(string filter);


    /// <summary>Gets the elements contained within this directory asynchronously.</summary>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>Returns a task that represents the asynchronous operation.</returns>
    public Task<IReadOnlyList<IElement>> GetElementsAsync(CancellationToken cancellationToken = default);


    /// <summary>Gets the elements contained within this directory asynchronously.</summary>
    /// <param name="filter">A filter to apply to the element names.</param>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>Returns a task that represents the asynchronous operation.</returns>
    public Task<IReadOnlyList<IElement>> GetElementsAsync(string filter, CancellationToken cancellationToken = default);


    /// <summary>Gets the directory at the specified path.</summary>
    /// <param name="path">The absolute or relative path.</param>
    /// <returns>The directory at the specified path.</returns>
    public IDirectory GetDirectory(string path);


    /// <summary>Gets the directory at the specified path asynchronously.</summary>
    /// <param name="path">The path of the directory to get.</param>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>Returns a task that represents the asynchronous operation.</returns>
    public Task<IDirectory> GetDirectoryAsync(string path, CancellationToken cancellationToken = default);


    /// <summary>Gets the file at the specified path.</summary>
    /// <param name="path">The absolute or relative path.</param>
    /// <returns>The file at the specified path.</returns>
    public IFile GetFile(string path);


    /// <summary>Gets the file at the specified path asynchronously.</summary>
    /// <param name="path">The path of the file to get.</param>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>Returns a task that represents the asynchronous operation.</returns>
    public Task<IFile> GetFileAsync(string path, CancellationToken cancellationToken = default);


    /// <summary>Gets the element at the specified path.</summary>
    /// <param name="path">The absolute or relative path.</param>
    /// <returns>The element at the specified path.</returns>
    public IElement GetElement(string path);


    /// <summary>Gets the element at the specified path asynchronously.</summary>
    /// <param name="path">The path of the element to get.</param>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>Returns a task that represents the asynchronous operation.</returns>
    public Task<IElement> GetElementAsync(string path, CancellationToken cancellationToken = default);


    /// <summary>Tries to get the element at the specified path.</summary>
    /// <param name="path">The path of the element to get.</param>
    /// <returns>Returns the element if it exists; otherwise, null.</returns>
    public IElement? TryGetElement(string path);


    /// <summary>Tries to get the element at the specified path asynchronously.</summary>
    /// <param name="path">The path of the element to get.</param>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>Returns a task that represents the asynchronous operation.</returns>
    public Task<IElement?> TryGetElementAsync(string path, CancellationToken cancellationToken = default);


    /// <summary>Checks if an element exists at the specified path.</summary>
    /// <param name="path">The path of the element to check.</param>
    /// <returns>Returns true if the element exists; otherwise, false.</returns>
    public bool Exists(string path);


    /// <summary>Checks if an element exists at the specified path asynchronously.</summary>
    /// <param name="path">The path of the element to check.</param>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>Returns a task that represents the asynchronous operation. The task result contains true if the element exists; otherwise, false.</returns>
    public Task<bool> ExistsAsync(string path, CancellationToken cancellationToken = default);


    /// <summary>Enumerates the elements contained within this directory asynchronously.</summary>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>Returns an asynchronous stream of elements.</returns>
    public IAsyncEnumerable<IElement> EnumerateElementsAsync(CancellationToken cancellationToken = default);


    /// <summary>Enumerates the elements contained within this directory asynchronously.</summary>
    /// <param name="filter">A filter to apply to the element names.</param>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>Returns an asynchronous stream of elements.</returns>
    public IAsyncEnumerable<IElement> EnumerateElementsAsync(string filter, CancellationToken cancellationToken = default);


    /// <summary>Creates a file at the specified path with the contents of the provided stream.</summary>
    /// <param name="path">The path to create the file at.</param>
    /// <param name="s">The stream containing the contents of the file.</param>
    /// <param name="overwrite">Whether to overwrite the file if it already exists at the destination.</param>
    /// <returns>The created file.</returns>
    public IFile CreateFile(string path, Stream s, bool overwrite = false);


    /// <summary>Creates a file at the specified path with the contents of the provided stream asynchronously.</summary>
    /// <param name="path">The path to create the file at.</param>
    /// <param name="s">The stream containing the contents of the file.</param>
    /// <param name="overwrite">Whether to overwrite the file if it already exists at the destination.</param>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>Returns a task that represents the asynchronous operation.</returns>
    public Task<IFile> CreateFileAsync(string path, Stream s, bool overwrite = false, CancellationToken cancellationToken = default);


    /// <summary>Creates a directory at the specified path.</summary>
    /// <param name="path">The path to create the directory at.</param>
    /// <returns>Returns the created directory.</returns>
    public IDirectory CreateDirectory(string path);


    /// <summary>Creates a directory at the specified path asynchronously.</summary>
    /// <param name="path">The path to create the directory at.</param>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>Returns a task that represents the asynchronous operation.</returns>
    public Task<IDirectory> CreateDirectoryAsync(string path, CancellationToken cancellationToken = default);


    /// <summary>Uploads a file from the local source to the specified path.</summary>
    /// <param name="path">The path to upload the file to.</param>
    /// <param name="localPath">The local source file path.</param>
    /// <param name="overwrite">Whether to overwrite the file if it already exists at the destination.</param>
    /// <returns>The uploaded file.</returns>
    public IFile UploadFile(string path, string localPath, bool overwrite = false);


    /// <summary>Uploads a file from the local source to the specified path asynchronously.</summary>
    /// <param name="path">The path to upload the file to.</param>
    /// <param name="localPath">The local source file path.</param>
    /// <param name="overwrite">Whether to overwrite the file if it already exists at the destination.</param>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>Returns a task that represents the asynchronous operation.</returns>
    public Task<IFile> UploadFileAsync(string path, string localPath, bool overwrite = false, CancellationToken cancellationToken = default);


    /// <summary>Uploads a directory from the local source to the specified path.</summary>
    /// <param name="path">The path to upload the directory to.</param>
    /// <param name="localPath">The local source directory path.</param>
    /// <param name="overwrite">Whether to overwrite the directory if it already exists at the destination.</param>
    /// <returns>The destination directory containing the uploaded contents.</returns>
    public IDirectory UploadDirectory(string path, string localPath, bool overwrite = false);


    /// <summary>Uploads a directory from the local source to the specified path asynchronously.</summary>
    /// <param name="path">The path to upload the directory to.</param>
    /// <param name="localPath">The local source directory path.</param>
    /// <param name="overwrite">Whether to overwrite the directory if it already exists at the destination.</param>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>Returns a task that represents the asynchronous operation.</returns>
    public Task<IDirectory> UploadDirectoryAsync(string path, string localPath, bool overwrite = false, CancellationToken cancellationToken = default);
}
