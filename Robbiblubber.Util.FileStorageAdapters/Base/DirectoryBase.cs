using System.Runtime.CompilerServices;

namespace Robbiblubber.Util.FileStorageAdapters.Base;



/// <summary>This class provides a base implementation of a directory.</summary>
public abstract class DirectoryBase: ElementBase, IDirectory, IElement
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // constructors                                                                                                     //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Creates a new instance of this class.</summary>
    protected DirectoryBase()
    {}



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // protected methods                                                                                                //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Checks if the specified name matches the specified filter.</summary>
    /// <param name="name">The name to check.</param>
    /// <param name="filter">The filter to check against.</param>
    /// <returns>Returns true if the name matches the filter; otherwise, false.</returns>
    protected virtual bool _Matches(string name, string filter)
    {
        return System.IO.Enumeration.FileSystemName.MatchesSimpleExpression(filter, name, ignoreCase: false);
    }


    /// <summary>Determines whether the specified directory represents this directory or one of its descendants.</summary>
    /// <param name="directory">The directory to check.</param>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>Returns a task that represents the asynchronous operation. The task result contains true if the directory represents this directory or one of its descendants; otherwise, false.</returns>
    protected virtual Task<bool> _IsSelfOrDescendantAsync(IDirectory directory, CancellationToken cancellationToken = default)
    {
        IDirectory? current = directory;

        while(current is not null)
        {
            if(ReferenceEquals(current, this)) { return Task.FromResult(true); }
            current = current.Parent;
        }

        return Task.FromResult(false);
    }


    /// <summary>Uploads the contents of a local directory to the specified destination directory.</summary>
    /// <param name="destination">The destination directory.</param>
    /// <param name="source">The local source directory.</param>
    /// <param name="overwrite">Whether to overwrite elements that already exist at the destination.</param>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>Returns a task that represents the asynchronous operation.</returns>
    protected virtual async Task _UploadDirectoryContentsAsync(IDirectory destination, DirectoryInfo source, bool overwrite, CancellationToken cancellationToken)
    {
        foreach(FileInfo i in source.EnumerateFiles())
        {
            cancellationToken.ThrowIfCancellationRequested();

            await destination.UploadFileAsync(i.Name, i.FullName, overwrite, cancellationToken).ConfigureAwait(false);
        }

        foreach(DirectoryInfo i in source.EnumerateDirectories())
        {
            cancellationToken.ThrowIfCancellationRequested();
            if((i.Attributes & FileAttributes.ReparsePoint) != 0) { throw new IOException($"Symbolic links and directory junctions are not supported: '{i.FullName}'."); }

            await destination.UploadDirectoryAsync(i.Name, i.FullName, overwrite, cancellationToken).ConfigureAwait(false);
        }
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // [override] ElementBase                                                                                           //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Copies the element to the specified directory asynchronously.</summary>
    /// <param name="dir">The directory to copy the element to.</param>
    /// <param name="name">The name to give the element in the directory.</param>
    /// <param name="overwrite">Whether to overwrite the element if it already exists in the directory.</param>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>Returns a task that represents the asynchronous operation.</returns>
    /// <remarks>Directory creation is not an exclusive reservation. A concurrently created destination directory may be reused; overwrite controls observed conflicts and individual file writes. Recursive transfers are not transactions.</remarks>
    public override async Task<IElement> CopyToAsync(IDirectory dir, string name, bool overwrite = false, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(dir);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        if(await _IsSelfOrDescendantAsync(dir, cancellationToken).ConfigureAwait(false)) { throw new InvalidOperationException("Cannot copy a directory to itself or one of its descendants."); }

        IElement? existing = await dir.TryGetElementAsync(name, cancellationToken).ConfigureAwait(false);
        IDirectory destination;

        if(existing is null)
        {
            destination = await dir.CreateDirectoryAsync(name, cancellationToken).ConfigureAwait(false);
        }
        else
        {
            if(!overwrite) { throw new IOException( $"An element named '{name}' already exists in directory '{dir.Path}'."); }

            if(existing is IDirectory existingDirectory)
            {
                if(await _IsSelfOrDescendantAsync(existingDirectory, cancellationToken).ConfigureAwait(false))
                {
                    throw new InvalidOperationException("Cannot copy a directory to itself or one of its descendants.");
                }
                destination = existingDirectory;
            }
            else
            {
                await existing.DeleteAsync(cancellationToken).ConfigureAwait(false);

                destination = await dir.CreateDirectoryAsync(name, cancellationToken).ConfigureAwait(false);
            }
        }

        await foreach(IElement i in EnumerateElementsAsync(cancellationToken).WithCancellation(cancellationToken).ConfigureAwait(false))
        {
            await i.CopyToAsync(destination, i.Name, overwrite,cancellationToken).ConfigureAwait(false);
        }

        return destination;
    }


    /// <summary>Uploads the element from the specified local path asynchronously.</summary>
    /// <param name="localPath">The local path to upload the element from.</param>
    /// <param name="overwrite">Whether to overwrite the element if it already exists at the destination.</param>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>Returns a task that represents the asynchronous operation.</returns>
    public override async Task UploadAsync(string localPath, bool overwrite = false, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(localPath);

        DirectoryInfo source = new DirectoryInfo(localPath);
        if(!source.Exists) { throw new DirectoryNotFoundException($"Local directory '{source.FullName}' was not found."); }
        if(!overwrite) { throw new IOException($"Directory '{Path}' already exists."); }

        cancellationToken.ThrowIfCancellationRequested();

        await _UploadDirectoryContentsAsync(this, source, overwrite, cancellationToken).ConfigureAwait(false);
    }


    /// <summary>Downloads the element to the specified local path asynchronously.</summary>
    /// <param name="localPath">The local path to download the element to.</param>
    /// <param name="overwrite">Whether to overwrite the element if it already exists at the destination.</param>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>Returns a task that represents the asynchronous operation.</returns>
    public override async Task DownloadAsync(string localPath, bool overwrite = false, CancellationToken cancellationToken = default)
    {
        string destination = System.IO.Path.GetFullPath(localPath);

        if(Directory.Exists(destination) && !overwrite) { throw new IOException($"Directory '{destination}' already exists."); }
        Directory.CreateDirectory(destination);

        await foreach(IElement i in EnumerateElementsAsync(cancellationToken).WithCancellation(cancellationToken).ConfigureAwait(false))
        {
            string elementPath = System.IO.Path.Combine(destination, i.Name);

            await i.DownloadAsync(elementPath, overwrite, cancellationToken).ConfigureAwait(false);
        }
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // [interface] IDirectory                                                                                           //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Gets the directories contained within this directory.</summary>
    public virtual IDirectory[] Directories
    {
        get { return GetDirectoriesAsync().GetAwaiter().GetResult().ToArray(); }
    }


    /// <summary>Gets the files contained within this directory.</summary>
    public virtual IFile[] Files
    {
        get { return GetFilesAsync().GetAwaiter().GetResult().ToArray(); }
    }


    /// <summary>Gets the elements contained within this directory.</summary>
    public virtual IElement[] Elements
    {
        get { return GetElementsAsync().GetAwaiter().GetResult().ToArray(); }
    }


    /// <summary>Gets the names of the directories contained within this directory.</summary>
    public virtual string[] DirectoryNames
    {
        get { return Directories.Select(i => i.Name).ToArray(); }
    }


    /// <summary>Gets the names of the files contained within this directory.</summary>
    public virtual string[] FileNames
    {
        get { return Files.Select(i => i.Name).ToArray(); }
    }


    /// <summary>Gets the names of the elements contained within this directory.</summary>
    public virtual string[] ElementNames
    {
        get { return Elements.Select(i => i.Name).ToArray(); }
    }


    /// <summary>Gets the directories contained within this directory.</summary>
    /// <returns>Returns a list of directories that match the filter.</returns>
    public IReadOnlyList<IDirectory> GetDirectories()
    {
        return GetDirectoriesAsync().GetAwaiter().GetResult();
    }


    /// <summary>Gets the directories contained within this directory.</summary>
    /// <param name="filter">A filter to apply to the directory names.</param>
    /// <returns>Returns a list of directories that match the filter.</returns>
    public virtual IReadOnlyList<IDirectory> GetDirectories(string filter)
    {
        return GetDirectoriesAsync(filter).GetAwaiter().GetResult();
    }


    /// <summary>Gets the directories contained within this directory asynchronously.</summary>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>Returns a task that represents the asynchronous operation.</returns>
    public virtual async Task<IReadOnlyList<IDirectory>> GetDirectoriesAsync(CancellationToken cancellationToken = default)
    {
        return (await GetElementsAsync(cancellationToken).ConfigureAwait(false)).OfType<IDirectory>().ToArray();
    }


    /// <summary>Gets the directories contained within this directory asynchronously.</summary>
    /// <param name="filter">A filter to apply to the directory names.</param>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>Returns a task that represents the asynchronous operation.</returns>
    public virtual async Task<IReadOnlyList<IDirectory>> GetDirectoriesAsync(string filter,CancellationToken cancellationToken = default)
    {
        return (await GetElementsAsync(filter, cancellationToken).ConfigureAwait(false)).OfType<IDirectory>().ToArray();
    }


    /// <summary>Gets the files contained within this directory.</summary>
    /// <returns>Returns a list of files that match the filter.</returns>
    public IReadOnlyList<IFile> GetFiles()
    {
        return GetFilesAsync().GetAwaiter().GetResult();
    }


    /// <summary>Gets the files contained within this directory.</summary>
    /// <param name="filter">A filter to apply to the file names.</param>
    /// <returns>Returns a list of files that match the filter.</returns>
    public virtual IReadOnlyList<IFile> GetFiles(string filter)
    {
        return GetFilesAsync(filter).GetAwaiter().GetResult();
    }


    /// <summary>Gets the files contained within this directory asynchronously.</summary>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>Returns a task that represents the asynchronous operation.</returns>
    public virtual async Task<IReadOnlyList<IFile>> GetFilesAsync(CancellationToken cancellationToken = default)
    {
        return (await GetElementsAsync(cancellationToken).ConfigureAwait(false)).OfType<IFile>().ToArray();
    }


    /// <summary>Gets the files contained within this directory asynchronously.</summary>
    /// <param name="filter">A filter to apply to the file names.</param>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>Returns a task that represents the asynchronous operation.</returns>
    public virtual async Task<IReadOnlyList<IFile>> GetFilesAsync(string filter, CancellationToken cancellationToken = default)
    {
        return (await GetElementsAsync(filter, cancellationToken).ConfigureAwait(false)).OfType<IFile>().ToArray();
    }


    /// <summary>Gets the elements contained within this directory.</summary>
    /// <returns>Returns a list of elements that match the filter.</returns>
    public IReadOnlyList<IElement> GetElements()
    {
        return GetElementsAsync().GetAwaiter().GetResult();
    }


    /// <summary>Gets the elements contained within this directory.</summary>
    /// <param name="filter">A filter to apply to the element names.</param>
    /// <returns>Returns a list of elements that match the filter.</returns>
    public virtual IReadOnlyList<IElement> GetElements(string filter)
    {
        return GetElementsAsync(filter).GetAwaiter().GetResult();
    }


    /// <summary>Gets the elements contained within this directory asynchronously.</summary>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>Returns a task that represents the asynchronous operation.</returns>
    public virtual async Task<IReadOnlyList<IElement>> GetElementsAsync(CancellationToken cancellationToken = default)
    {
        List<IElement> result = new();
        await foreach(IElement i in EnumerateElementsAsync(cancellationToken).WithCancellation(cancellationToken).ConfigureAwait(false))
        {
            result.Add(i);
        }

        return result;
    }


    /// <summary>Gets the elements contained within this directory asynchronously.</summary>
    /// <param name="filter">A filter to apply to the element names.</param>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>Returns a task that represents the asynchronous operation.</returns>
    public virtual async Task<IReadOnlyList<IElement>> GetElementsAsync(string filter, CancellationToken cancellationToken = default)
    {
        List<IElement> result = new();
        await foreach(IElement i in EnumerateElementsAsync(filter, cancellationToken).WithCancellation(cancellationToken).ConfigureAwait(false))
        {
            result.Add(i);
        }

        return result;
    }


    /// <summary>Gets the directory at the specified path.</summary>
    /// <param name="path">The absolute or relative path.</param>
    /// <returns>The directory at the specified path.</returns>
    public virtual IDirectory GetDirectory(string path)
    {
        return GetDirectoryAsync(path).GetAwaiter().GetResult();
    }


    /// <summary>Gets the directory at the specified path asynchronously.</summary>
    /// <param name="path">The path of the directory to get.</param>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>Returns a task that represents the asynchronous operation.</returns>
    public virtual async Task<IDirectory> GetDirectoryAsync(string path, CancellationToken cancellationToken = default)
    {
        return (await GetElementAsync(path, cancellationToken).ConfigureAwait(false)) as IDirectory ?? throw new DirectoryNotFoundException($"'{path}' is not a directory.");
    }


    /// <summary>Gets the file at the specified path.</summary>
    /// <param name="path">The absolute or relative path.</param>
    /// <returns>The file at the specified path.</returns>
    public virtual IFile GetFile(string path)
    {
        return GetFileAsync(path).GetAwaiter().GetResult();
    }


    /// <summary>Gets the file at the specified path asynchronously.</summary>
    /// <param name="path">The path of the file to get.</param>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>Returns a task that represents the asynchronous operation.</returns>
    public virtual async Task<IFile> GetFileAsync(string path, CancellationToken cancellationToken = default)
    {
        return (await GetElementAsync(path, cancellationToken).ConfigureAwait(false)) as IFile ?? throw new FileNotFoundException($"'{path}' is not a file.", path);
    }


    /// <summary>Gets the element at the specified path.</summary>
    /// <param name="path">The absolute or relative path.</param>
    /// <returns>The element at the specified path.</returns>
    public virtual IElement GetElement(string path)
    {
        return GetElementAsync(path).GetAwaiter().GetResult();
    }


    /// <summary>Gets the element at the specified path asynchronously.</summary>
    /// <param name="path">The path of the element to get.</param>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>Returns a task that represents the asynchronous operation.</returns>
    public virtual async Task<IElement> GetElementAsync(string path, CancellationToken cancellationToken = default)
    {
        return await TryGetElementAsync(path, cancellationToken).ConfigureAwait(false) ?? throw new FileNotFoundException( $"Element '{path}' was not found.", path);
    }


    /// <summary>Tries to get the element at the specified path.</summary>
    /// <param name="path">The path of the element to get.</param>
    /// <returns>Returns the element if it exists; otherwise, null.</returns>
    public virtual IElement? TryGetElement(string path)
    {
        return TryGetElementAsync(path).GetAwaiter().GetResult();
    }


    /// <summary>Tries to get the element at the specified path asynchronously.</summary>
    /// <param name="path">The path of the element to get.</param>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>Returns a task that represents the asynchronous operation.</returns>
    public virtual async Task<IElement?> TryGetElementAsync(string path, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        (IDirectory directory, string name) = await _ResolvePathAsync(this, path, cancellationToken).ConfigureAwait(false);

        await foreach(IElement i in directory.EnumerateElementsAsync(cancellationToken).WithCancellation(cancellationToken).ConfigureAwait(false))
        {
            if(string.Equals(i.Name, name, StringComparison.Ordinal)) { return i; }
        }

        return null;
    }


    /// <summary>Checks if an element exists at the specified path.</summary>
    /// <param name="path">The path of the element to check.</param>
    /// <returns>Returns true if the element exists; otherwise, false.</returns>
    public virtual bool Exists(string path)
    {
        return (TryGetElement(path) is not null);
    }


    /// <summary>Checks if an element exists at the specified path asynchronously.</summary>
    /// <param name="path">The path of the element to check.</param>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>Returns a task that represents the asynchronous operation. The task result contains true if the element exists; otherwise, false.</returns>
    public virtual async Task<bool> ExistsAsync(string path, CancellationToken cancellationToken = default)
    {
        return (await TryGetElementAsync(path, cancellationToken).ConfigureAwait(false) is not null);
    }


    /// <summary>Enumerates the elements contained within this directory asynchronously.</summary>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>Returns an asynchronous stream of elements.</returns>
    public abstract IAsyncEnumerable<IElement> EnumerateElementsAsync(CancellationToken cancellationToken = default);


    /// <summary>Enumerates the elements contained within this directory asynchronously.</summary>
    /// <param name="filter">A filter to apply to the element names.</param>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>Returns an asynchronous stream of elements.</returns>
    public virtual async IAsyncEnumerable<IElement> EnumerateElementsAsync(string filter, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filter);

        await foreach(IElement i in EnumerateElementsAsync(cancellationToken).WithCancellation(cancellationToken).ConfigureAwait(false))
        {
            if(_Matches(i.Name, filter)) { yield return i; }
        }
    }


    /// <summary>Creates a file at the specified path with the contents of the provided stream.</summary>
    /// <param name="path">The path to create the file at.</param>
    /// <param name="s">The stream containing the contents of the file.</param>
    /// <param name="overwrite">Whether to overwrite the file if it already exists at the destination.</param>
    /// <returns>The created file.</returns>
    public virtual IFile CreateFile(string path, Stream s, bool overwrite = false)
    {
        return CreateFileAsync(path, s, overwrite).GetAwaiter().GetResult();
    }


    /// <summary>Creates a file at the specified path with the contents of the provided stream asynchronously.</summary>
    /// <param name="path">The path to create the file at.</param>
    /// <param name="s">The stream containing the contents of the file.</param>
    /// <param name="overwrite">Whether to overwrite the file if it already exists at the destination.</param>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>Returns a task that represents the asynchronous operation.</returns>
    public abstract Task<IFile> CreateFileAsync(string path, Stream s, bool overwrite = false, CancellationToken cancellationToken = default);


    /// <summary>Creates a directory at the specified path.</summary>
    /// <param name="path">The path to create the directory at.</param>
    /// <returns>Returns the created directory.</returns>
    public virtual IDirectory CreateDirectory(string path)
    {
        return CreateDirectoryAsync(path).GetAwaiter().GetResult();
    }


    /// <summary>Creates a directory at the specified path asynchronously.</summary>
    /// <param name="path">The path to create the directory at.</param>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>Returns a task that represents the asynchronous operation.</returns>
    public abstract Task<IDirectory> CreateDirectoryAsync(string path, CancellationToken cancellationToken = default);


    /// <summary>Uploads a file from the local source to the specified path.</summary>
    /// <param name="path">The path to upload the file to.</param>
    /// <param name="localPath">The local source file path.</param>
    /// <param name="overwrite">Whether to overwrite the file if it already exists at the destination.</param>
    /// <returns>The uploaded file.</returns>
    public virtual IFile UploadFile(string path, string localPath, bool overwrite = false)
    {
        return UploadFileAsync(path, localPath, overwrite).GetAwaiter().GetResult();
    }


    /// <summary>Uploads a file from the local source to the specified path asynchronously.</summary>
    /// <param name="path">The path to upload the file to.</param>
    /// <param name="localPath">The local source file path.</param>
    /// <param name="overwrite">Whether to overwrite the file if it already exists at the destination.</param>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>Returns a task that represents the asynchronous operation.</returns>
    public virtual async Task<IFile> UploadFileAsync(string path, string localPath, bool overwrite = false, CancellationToken cancellationToken = default)
    {
        await using FileStream stream = new FileStream(localPath, FileMode.Open, FileAccess.Read, FileShare.Read, bufferSize: 81920, useAsync: true);
        return await CreateFileAsync(path, stream, overwrite, cancellationToken).ConfigureAwait(false);
    }


    /// <summary>Uploads a directory from the local source to the specified path.</summary>
    /// <param name="path">The path to upload the directory to.</param>
    /// <param name="localPath">The local source directory path.</param>
    /// <param name="overwrite">Whether to overwrite the directory if it already exists at the destination.</param>
    /// <returns>The destination directory containing the uploaded contents.</returns>
    public virtual IDirectory UploadDirectory(string path, string localPath, bool overwrite = false)
    {
        return UploadDirectoryAsync(path, localPath, overwrite).GetAwaiter().GetResult();
    }


    /// <summary>Uploads a directory from the local source to the specified path asynchronously.</summary>
    /// <param name="path">The path to upload the directory to.</param>
    /// <param name="localPath">The local source directory path.</param>
    /// <param name="overwrite">Whether to overwrite the directory if it already exists at the destination.</param>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>Returns a task that represents the asynchronous operation.</returns>
    /// <remarks>Directory creation is not an exclusive reservation. A concurrently created destination directory may be reused; overwrite controls observed conflicts and individual file writes. Recursive transfers are not transactions.</remarks>
    public virtual async Task<IDirectory> UploadDirectoryAsync(string path, string localPath, bool overwrite = false, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentException.ThrowIfNullOrWhiteSpace(localPath);

        DirectoryInfo source = new DirectoryInfo(localPath);
        if(!source.Exists) { throw new DirectoryNotFoundException($"Local directory '{source.FullName}' was not found."); }

        cancellationToken.ThrowIfCancellationRequested();

        IElement? existing = await TryGetElementAsync(path, cancellationToken).ConfigureAwait(false);
        IDirectory destination;

        if(existing is null)
        {
            destination = await CreateDirectoryAsync(path, cancellationToken).ConfigureAwait(false);
        }
        else if(existing is IDirectory existingDirectory)
        {
            if(!overwrite) { throw new IOException($"Directory '{path}' already exists."); }

            destination = existingDirectory;
        }
        else
        {
            if(!overwrite) { throw new IOException($"An element named '{path}' already exists."); }

            await existing.DeleteAsync(cancellationToken).ConfigureAwait(false);
            destination = await CreateDirectoryAsync(path, cancellationToken).ConfigureAwait(false);
        }

        await _UploadDirectoryContentsAsync(destination, source, overwrite, cancellationToken).ConfigureAwait(false);

        return destination;
    }
}
