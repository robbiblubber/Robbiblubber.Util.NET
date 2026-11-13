namespace Robbiblubber.Util.FileStorageAdapters.SharePoint;

using System.Runtime.CompilerServices;

using Robbiblubber.Util.FileStorageAdapters.Base;



/// <summary>This class represents a directory in a SharePoint document library.</summary>
public sealed class SharePointDirectory: DirectoryBase, IDirectory, IElement
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // private members                                                                                                  //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>SharePoint element info.</summary>
    private readonly _SharePointElementInfo _Info;



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // constructors                                                                                                     //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Creates a new instance of this class.</summary>
    /// <param name="adapter">The SharePoint adapter.</param>
    /// <param name="info">The SharePoint element info.</param>
    internal SharePointDirectory(SharePointAdapter adapter, _SharePointElementInfo info)
    {
        ArgumentNullException.ThrowIfNull(adapter);
        if(!info.IsDirectory) { throw new ArgumentException("The SharePoint element is not a directory.", nameof(info)); }

        _Adapter = adapter;
        _Info = info;
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // internal properties                                                                                              //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Gets the SharePoint adapter.</summary>
    internal SharePointAdapter _Adapter
    {
        get; private set;
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // private methods                                                                                                  //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Resolves a SharePoint path relative to this directory.</summary>
    /// <param name="path">The absolute or relative path.</param>
    /// <returns>The normalized SharePoint path.</returns>
    private string _ResolveSharePointPath(string path)
    {
        return SharePointAdapter._NormalizePath(_Info.Path, path);
    }


    /// <summary>Creates a new file in this directory.</summary>
    /// <param name="path">The path of the file to create.</param>
    /// <param name="stream">The stream containing the file content.</param>
    /// <param name="overwrite">Whether to overwrite the file if it already exists.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>The created file.</returns>
    private async Task<IFile> _CreateFileCoreAsync(string path, Stream stream, bool overwrite, CancellationToken cancellationToken)
    {
        (IDirectory directory, string name) = await _Adapter._ResolvePathAsync(this, path, cancellationToken).ConfigureAwait(false);
        SharePointDirectory destination = directory as SharePointDirectory ?? throw new InvalidOperationException("The resolved destination is not a SharePoint directory of this adapter.");
        if(!ReferenceEquals(_Adapter, destination._Adapter))
        {
            throw new InvalidOperationException("The resolved destination belongs to another SharePoint adapter.");
        }

        string remotePath = SharePointAdapter._NormalizePath(destination.Path, name);
        _SharePointElementInfo info = await _Adapter._WriteFileAsync(remotePath, stream, overwrite, cancellationToken).ConfigureAwait(false);

        return new SharePointFile(_Adapter, info);
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // [override] DirectoryBase                                                                                         //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <inheritdoc />
    protected override bool _Matches(string name, string filter)
    {
        return System.IO.Enumeration.FileSystemName.MatchesSimpleExpression(filter, name, ignoreCase: true);
    }


    /// <inheritdoc />
    protected override Task<(IDirectory Directory, string Name)> _ResolvePathAsync(IElement element, string path, CancellationToken cancellationToken)
    {
        return _Adapter._ResolvePathAsync(element, path, cancellationToken);
    }


    /// <inheritdoc />
    protected override Task<bool> _IsSelfOrDescendantAsync(IDirectory directory, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if(directory is not SharePointDirectory sharePointDirectory || !ReferenceEquals(_Adapter, sharePointDirectory._Adapter)) { return Task.FromResult(false); }

        string source = _Info.Path.TrimEnd('/');
        string destination = sharePointDirectory._Info.Path.TrimEnd('/');
        if(source.Length == 0) { source = "/"; }
        if(destination.Length == 0) { destination = "/"; }

        bool isSelf = string.Equals(source, destination, StringComparison.OrdinalIgnoreCase);
        bool isDescendant = source == "/" ? destination.StartsWith("/", StringComparison.Ordinal) : destination.StartsWith(source + "/", StringComparison.OrdinalIgnoreCase);

        return Task.FromResult(isSelf || isDescendant);
    }


    /// <inheritdoc />
    public override string Name
    {
        get { return _Info.Name; }
    }


    /// <inheritdoc />
    public override long Size
    {
        get { return _Info.Size; }
    }


    /// <inheritdoc />
    public override IDirectory? Parent
    {
        get
        {
            if(_Info.Path == "/") { return null; }

            string parentPath = SharePointAdapter._GetParentPath(_Info.Path);
            _SharePointElementInfo? info = _Adapter._GetInfo(parentPath);

            if(info is null || !info.Value.IsDirectory) { throw new DirectoryNotFoundException($"SharePoint directory '{parentPath}' was not found."); }

            return new SharePointDirectory(_Adapter, info.Value);
        }
    }


    /// <inheritdoc />
    public override string Path
    {
        get { return _Info.Path; }
    }


    /// <inheritdoc />
    public override DateTimeOffset? CreatedAt
    {
        get { return _Info.CreatedAt; }
    }


    /// <inheritdoc />
    public override DateTimeOffset? ModifiedAt
    {
        get { return _Info.ModifiedAt; }
    }


    /// <inheritdoc />
    public override string? ContentType
    {
        get { return null; }
    }


    /// <inheritdoc />
    public override string? ETag
    {
        get { return _Info.ETag; }
    }


    /// <inheritdoc />
    public override Task DeleteAsync(CancellationToken cancellationToken = default)
    {
        return _Adapter._DeleteAsync(_Info, cancellationToken);
    }


    /// <inheritdoc />
    public override Task<IElement> CopyToAsync(IDirectory dir, string name, bool overwrite = false, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(dir);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        if(dir is SharePointDirectory destination && ReferenceEquals(_Adapter, destination._Adapter))
        {
            string sourcePath = _Info.Path.TrimEnd('/');
            string destinationPath = SharePointAdapter._NormalizePath(destination.Path, name).TrimEnd('/');
            if(sourcePath.Length == 0) { sourcePath = "/"; }
            if(destinationPath.Length == 0) { destinationPath = "/"; }

            bool isSelf = string.Equals(sourcePath, destinationPath, StringComparison.OrdinalIgnoreCase);
            bool isDescendant = sourcePath == "/" ? destinationPath.StartsWith("/", StringComparison.Ordinal) : destinationPath.StartsWith(sourcePath + "/", StringComparison.OrdinalIgnoreCase);

            if(isSelf || isDescendant) { throw new InvalidOperationException("Cannot copy a SharePoint directory to itself or one of its descendants."); }
        }

        return base.CopyToAsync(dir, name, overwrite, cancellationToken);
    }


    /// <inheritdoc />
    public override async IAsyncEnumerable<IElement> EnumerateElementsAsync([EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        IReadOnlyList<_SharePointElementInfo> elements = await _Adapter._GetListingAsync(_Info, cancellationToken).ConfigureAwait(false);

        foreach(_SharePointElementInfo i in elements)
        {
            cancellationToken.ThrowIfCancellationRequested();
            yield return _Adapter._CreateElement(i);
        }
    }


    /// <inheritdoc />
    public override async Task<IElement?> TryGetElementAsync(string path, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        _SharePointElementInfo? info = await _Adapter._GetInfoAsync(_ResolveSharePointPath(path), cancellationToken).ConfigureAwait(false);

        return info is null ? null : _Adapter._CreateElement(info.Value);
    }


    /// <inheritdoc />
    public override async Task<IFile> CreateFileAsync(string path, Stream s, bool overwrite = false, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(s);
        if(!s.CanRead) { throw new ArgumentException("The source stream is not readable.", nameof(s)); }
        if(s.CanSeek) { return await _CreateFileCoreAsync(path, s, overwrite, cancellationToken).ConfigureAwait(false); }

        string temporaryPath = System.IO.Path.GetTempFileName();
        try
        {
            await using FileStream temporary = new(temporaryPath,
                                                   FileMode.Create,
                                                   FileAccess.ReadWrite,
                                                   FileShare.None,
                                                   bufferSize: 81920,
                                                   useAsync: true);
            await s.CopyToAsync(temporary, cancellationToken).ConfigureAwait(false);
            await temporary.FlushAsync(cancellationToken).ConfigureAwait(false);
            temporary.Position = 0;
            return await _CreateFileCoreAsync(path, temporary, overwrite, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            try { File.Delete(temporaryPath); }
            catch(Exception) {}
        }
    }


    /// <inheritdoc />
    public override async Task<IDirectory> CreateDirectoryAsync(string path, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        _SharePointElementInfo info = await _Adapter._CreateDirectoryTreeAsync(_ResolveSharePointPath(path), cancellationToken).ConfigureAwait(false);

        return new SharePointDirectory(_Adapter, info);
    }
}
