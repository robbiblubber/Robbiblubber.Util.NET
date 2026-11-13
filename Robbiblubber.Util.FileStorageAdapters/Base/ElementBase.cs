namespace Robbiblubber.Util.FileStorageAdapters.Base;



/// <summary>This abstract class provides a base implementation for elements.</summary>
public abstract class ElementBase: IElement
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // constructors                                                                                                     //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Creates a new instance of this class.</summary>
    protected ElementBase()
    {}



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // protected methods                                                                                                //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Gets the root directory of the specified element.</summary>
    /// <param name="element">The element to get the root directory for.</param>
    /// <returns>Returns the root directory of the specified element.</returns>
    protected virtual IDirectory _GetRoot(IElement element)
    {
        IDirectory? parent = element.Parent;
        if(parent is null)
        {
            if(element is IDirectory dir) { return dir; }

            throw new InvalidOperationException("The element does not have a parent directory.");
        }

        IDirectory root = parent;
        while(root.Parent is not null)
        {
            root = root.Parent;
        }

        return root;
    }


    /// <summary>Resolves the destination directory and name from the specified path.</summary>
    /// <param name="element">The element to resolve the destination for.</param>
    /// <param name="path">The path to resolve.</param>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>Returns a tuple containing the resolved directory and name.</returns>
    protected virtual async Task<(IDirectory Directory, string Name)> _ResolvePathAsync(IElement element, string path, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(element);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        string normalizedPath = path.Replace('\\', '/');
        IDirectory directory;

        if(normalizedPath.StartsWith('/'))
        {
            directory = _GetRoot(element);
        }
        else if(element is IDirectory)
        {
            directory = (IDirectory) element;
        }
        else
        {
            directory = element.Parent ?? throw new InvalidOperationException( "The element is a non-directory root.");
        }

        string[] route = normalizedPath.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if(route.Length == 0) { throw new ArgumentException("The path does not contain an element name.", nameof(path)); }

        string name = route[^1];
        if(name is "." or "..") { throw new ArgumentException("The path must end with an element name.", nameof(path)); }

        foreach(string i in route[..^1])
        {
            cancellationToken.ThrowIfCancellationRequested();

            if(i == ".") { continue; }
            if(i == "..") { directory = directory.Parent ?? directory; continue; }

            directory = await directory.GetDirectoryAsync(i, cancellationToken).ConfigureAwait(false);
        }

        return (directory, name);
    }


    /// <summary>Checks if the specified directory and name refer to the same destination as the current element.</summary>
    /// <param name="directory">The destination directory.</param>
    /// <param name="name">The destination name or relative path.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>A task indicating whether the destination identifies this element.</returns>
    protected virtual Task<bool> _IsSameDestinationAsync(IDirectory directory, string name, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(ReferenceEquals(directory, Parent) && string.Equals(name, Name, StringComparison.Ordinal));
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // [interface] IElement                                                                                             //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Gets the name of the element.</summary>
    public abstract string Name
    {
        get;
    }


    /// <summary>Gets the size of the element.</summary>
    public abstract long Size
    {
        get;
    }


    /// <summary>Gets the parent directory of the element.</summary>
    public abstract IDirectory? Parent
    {
        get;
    }


    /// <summary>Gets the path of the element.</summary>
    public abstract string Path
    {
        get;
    }


    /// <summary>Gets the creation date of the element.</summary>
    public abstract DateTimeOffset? CreatedAt
    {
        get;
    }


    /// <summary>Gets the last modified date of the element.</summary>
    public abstract DateTimeOffset? ModifiedAt
    {
        get;
    }


    /// <summary>Gets the content type of the element.</summary>
    public abstract string? ContentType
    {
        get;
    }


    /// <summary>Gets the ETag of the element.</summary>
    public abstract string? ETag
    {
        get;
    }


    /// <summary>Deletes the element.</summary>
    public virtual void Delete()
    {
        DeleteAsync().GetAwaiter().GetResult();
    }


    /// <summary>Deletes the element asynchronously.</summary>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>Returns a task that represents the asynchronous operation.</returns>
    public abstract Task DeleteAsync(CancellationToken cancellationToken = default);


    /// <summary>Moves the element to the specified path.</summary>
    /// <param name="path">The path to move the element to.</param>
    /// <param name="overwrite">Whether to overwrite the element if it already exists at the destination.</param>
    /// <returns>The element at the destination after the move.</returns>
    public virtual IElement MoveTo(string path, bool overwrite = false)
    {
        return MoveToAsync(path, overwrite).GetAwaiter().GetResult();
    }


    /// <summary>Moves the element to the specified path asynchronously.</summary>
    /// <param name="path">The path to move the element to.</param>
    /// <param name="overwrite">Whether to overwrite the element if it already exists at the destination.</param>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>Returns a task that represents the asynchronous operation.</returns>
    public virtual async Task<IElement> MoveToAsync(string path, bool overwrite = false, CancellationToken cancellationToken = default)
    {
            var (directory, name) = await _ResolvePathAsync(this, path, cancellationToken).ConfigureAwait(false);

        return await MoveToAsync(directory, name, overwrite, cancellationToken).ConfigureAwait(false);
    }


    /// <summary>Moves the element to the specified directory.</summary>
    /// <param name="dir">The directory to move the element to.</param>
    /// <param name="overwrite">Whether to overwrite the element if it already exists in the directory.</param>
    /// <returns>The element at the destination after the move.</returns>
    public virtual IElement MoveTo(IDirectory dir, bool overwrite = false)
    {
        return MoveToAsync(dir, overwrite).GetAwaiter().GetResult();
    }


    /// <summary>Moves the element to the specified directory asynchronously.</summary>
    /// <param name="dir">The directory to move the element to.</param>
    /// <param name="overwrite">Whether to overwrite the element if it already exists in the directory.</param>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>Returns a task that represents the asynchronous operation.</returns>
    public virtual async Task<IElement> MoveToAsync(IDirectory dir, bool overwrite = false, CancellationToken cancellationToken = default)
    {
        return await MoveToAsync(dir, Name, overwrite, cancellationToken).ConfigureAwait(false);
    }


    /// <summary>Moves the element to the specified directory.</summary>
    /// <param name="dir">The directory to move the element to.</param>
    /// <param name="name">The name to give the element in the directory.</param>
    /// <param name="overwrite">Whether to overwrite the element if it already exists in the directory.</param>
    /// <returns>The element at the destination after the move.</returns>
    public virtual IElement MoveTo(IDirectory dir, string name, bool overwrite = false)
    {
        return MoveToAsync(dir, name, overwrite).GetAwaiter().GetResult();
    }


    /// <summary>Moves the element to the specified directory asynchronously.</summary>
    /// <param name="dir">The directory to move the element to.</param>
    /// <param name="name">The name to give the element in the directory.</param>
    /// <param name="overwrite">Whether to overwrite the element if it already exists in the directory.</param>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>Returns a task that represents the asynchronous operation.</returns>
    /// <remarks>The fallback copies and then deletes the source. Callers must prevent concurrent mutation of the source for the entire operation. A destination may remain when copying succeeds but deletion fails.</remarks>
    public virtual async Task<IElement> MoveToAsync(IDirectory dir, string name, bool overwrite = false, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(dir);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        IElement rval = await CopyToAsync(dir, name, overwrite, cancellationToken).ConfigureAwait(false);
        await DeleteAsync(cancellationToken).ConfigureAwait(false);

        return rval;
    }


    /// <summary>Copies the element to the specified path.</summary>
    /// <param name="path">The path to copy the element to.</param>
    /// <param name="overwrite">Whether to overwrite the element if it already exists at the destination.</param>
    /// <returns>The copied element at the destination.</returns>
    public virtual IElement CopyTo(string path, bool overwrite = false)
    {
        return CopyToAsync(path, overwrite).GetAwaiter().GetResult();
    }


    /// <summary>Copies the element to the specified path asynchronously.</summary>
    /// <param name="path">The path to copy the element to.</param>
    /// <param name="overwrite">Whether to overwrite the element if it already exists at the destination.</param>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>Returns a task that represents the asynchronous operation.</returns>
    public virtual async Task<IElement> CopyToAsync(string path, bool overwrite = false, CancellationToken cancellationToken = default)
    {
        (IDirectory directory, string name) = await _ResolvePathAsync(this, path, cancellationToken).ConfigureAwait(false);

        return await CopyToAsync(directory, name, overwrite, cancellationToken).ConfigureAwait(false);
    }


    /// <summary>Copies the element to the specified directory.</summary>
    /// <param name="dir">The directory to copy the element to.</param>
    /// <param name="overwrite">Whether to overwrite the element if it already exists in the directory.</param>
    /// <returns>The copied element at the destination.</returns>
    public virtual IElement CopyTo(IDirectory dir, bool overwrite = false)
    {
        return CopyToAsync(dir, overwrite).GetAwaiter().GetResult();
    }


    /// <summary>Copies the element to the specified directory asynchronously.</summary>
    /// <param name="dir">The directory to copy the element to.</param>
    /// <param name="overwrite">Whether to overwrite the element if it already exists in the directory.</param>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>Returns a task that represents the asynchronous operation.</returns>
    public virtual Task<IElement> CopyToAsync(IDirectory dir, bool overwrite = false, CancellationToken cancellationToken = default)
    {
        return CopyToAsync(dir, Name, overwrite, cancellationToken);
    }


    /// <summary>Copies the element to the specified directory.</summary>
    /// <param name="dir">The directory to copy the element to.</param>
    /// <param name="name">The name to give the element in the directory.</param>
    /// <param name="overwrite">Whether to overwrite the element if it already exists in the directory.</param>
    /// <returns>The copied element at the destination.</returns>
    public virtual IElement CopyTo(IDirectory dir, string name, bool overwrite = false)
    {
        return CopyToAsync(dir, name, overwrite).GetAwaiter().GetResult();
    }


    /// <summary>Copies the element to the specified directory asynchronously.</summary>
    /// <param name="dir">The directory to copy the element to.</param>
    /// <param name="name">The name to give the element in the directory.</param>
    /// <param name="overwrite">Whether to overwrite the element if it already exists in the directory.</param>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>Returns a task that represents the asynchronous operation.</returns>
    public abstract Task<IElement> CopyToAsync(IDirectory dir, string name, bool overwrite = false, CancellationToken cancellationToken = default);


    /// <summary>Uploads the element from the specified local path.</summary>
    /// <param name="localPath">The local path to upload the element from.</param>
    /// <param name="overwrite">Whether to overwrite the element if it already exists at the destination.</param>
    public virtual void Upload(string localPath, bool overwrite = false)
    {
        UploadAsync(localPath, overwrite).GetAwaiter().GetResult();
    }


    /// <summary>Uploads the element from the specified local path asynchronously.</summary>
    /// <param name="localPath">The local path to upload the element from.</param>
    /// <param name="overwrite">Whether to overwrite the element if it already exists at the destination.</param>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>Returns a task that represents the asynchronous operation.</returns>
    public abstract Task UploadAsync(string localPath, bool overwrite = false, CancellationToken cancellationToken = default);


    /// <summary>Downloads the element to the specified local path.</summary>
    /// <param name="localPath">The local path to download the element to.</param>
    /// <param name="overwrite">Whether to overwrite the element if it already exists at the destination.</param>
    public virtual void Download(string localPath, bool overwrite = false)
    {
        DownloadAsync(localPath, overwrite).GetAwaiter().GetResult();
    }


    /// <summary>Downloads the element to the specified local path asynchronously.</summary>
    /// <param name="localPath">The local path to download the element to.</param>
    /// <param name="overwrite">Whether to overwrite the element if it already exists at the destination.</param>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>Returns a task that represents the asynchronous operation.</returns>
    public abstract Task DownloadAsync(string localPath, bool overwrite = false, CancellationToken cancellationToken = default);
}
