namespace Robbiblubber.Util.FileStorageAdapters.Ssh;

using System.Runtime.CompilerServices;

using Robbiblubber.Util.FileStorageAdapters.Base;



/// <summary>This class represents a directory accessed through SFTP.</summary>
public sealed class SftpDirectory: DirectoryBase, IDirectory, IElement
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // private members                                                                                                  //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>The SFTP adapter used to access the directory.</summary>
    private readonly SftpAdapter _Adapter;

    /// <summary>The SFTP element information for the directory.</summary>
    private readonly _SftpElementInfo _Info;



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // constructors                                                                                                     //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Creates a new new instance of this class.</summary>
    /// <param name="adapter">The SFTP adapter used to access the directory.</param>
    /// <param name="info">The SFTP element information for the directory.</param>
    /// <exception cref="ArgumentException"></exception>
    internal SftpDirectory(SftpAdapter adapter, _SftpElementInfo info)
    {
        ArgumentNullException.ThrowIfNull(adapter);
        if(!info.IsDirectory) { throw new ArgumentException("The SFTP element is not a directory.", nameof(info)); }

        _Adapter = adapter;
        _Info = info;
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // private methods                                                                                                  //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Resolves a relative path to an absolute SFTP path.</summary>
    /// <param name="path">The relative path to resolve.</param>
    /// <returns>Returns the absolute SFTP path.</returns>
    private string _ResolveSftpPath(string path)
    {
        return SftpAdapter._NormalizePath(_Info.Path, path);
    }


    /// <summary>Creates a new file in the directory.</summary>
    /// <param name="path">The relative path of the file to create.</param>
    /// <param name="stream">The stream containing the file's content.</param>
    /// <param name="overwrite">Whether to overwrite the file if it already exists.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>Returns the created file.</returns>
    private async Task<IFile> _CreateFileCoreAsync(string path, Stream stream, bool overwrite, CancellationToken cancellationToken)
    {
        string remotePath = _ResolveSftpPath(path);
        await _Adapter._WriteFileAsync(remotePath, stream, overwrite, cancellationToken).ConfigureAwait(false);

        _SftpElementInfo? info = await _Adapter._GetInfoAsync(remotePath, cancellationToken).ConfigureAwait(false);
        if(info is null || info.Value.IsDirectory) { throw new IOException($"SFTP file '{remotePath}' could not be created."); }

        return new SftpFile(_Adapter, info.Value);
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // public properties                                                                                                //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Gets the SFTP adapter used to access the directory.</summary>
    public SftpAdapter Adapter
    {
        get { return _Adapter; }
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // [override] DirectoryBase                                                                                         //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <inheritdoc />
    protected override Task<(IDirectory Directory, string Name)> _ResolvePathAsync(IElement element, string path, CancellationToken cancellationToken)
    {
        return _Adapter._ResolvePathAsync(element, path, cancellationToken);
    }


    /// <inheritdoc />
    protected override Task<bool> _IsSelfOrDescendantAsync(IDirectory directory, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if(directory is not SftpDirectory sftpDirectory || !ReferenceEquals(_Adapter, sftpDirectory._Adapter))
        {
            return Task.FromResult(false);
        }

        string source = _Info.Path.TrimEnd('/');
        string destination = sftpDirectory._Info.Path.TrimEnd('/');
        if(source.Length == 0) { source = "/"; }
        if(destination.Length == 0) { destination = "/"; }

        bool isSelf = string.Equals(source, destination, StringComparison.Ordinal);
        bool isDescendant = source == "/" ? destination.StartsWith("/", StringComparison.Ordinal) : destination.StartsWith(source + "/", StringComparison.Ordinal);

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
        get { return _Adapter._GetDirectorySize(_Info.Path, _Info.IsLink); }
    }


    /// <inheritdoc />
    public override IDirectory? Parent
    {
        get
        {
            if(_Info.Path == "/") { return null; }
            string parentPath = SftpAdapter._GetParentPath(_Info.Path);
            _SftpElementInfo? info = _Adapter._GetInfo(parentPath);

            if(info is null || !info.Value.IsDirectory) { throw new DirectoryNotFoundException($"SFTP directory '{parentPath}' was not found."); }

            return new SftpDirectory(_Adapter, info.Value);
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
        get { return null; }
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
        get { return null; }
    }


    /// <inheritdoc />
    public override Task DeleteAsync(CancellationToken cancellationToken = default)
    {
        return _Adapter._DeleteDirectoryAsync(_Info.Path, _Info.IsLink, cancellationToken);
    }


    /// <inheritdoc />
    public override Task<IElement> CopyToAsync(IDirectory dir, string name, bool overwrite = false, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(dir);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        if(_Info.IsLink) { throw new NotSupportedException($"Recursive transfer of symbolic SFTP directory links is not supported: '{_Info.Path}'."); }

        if(dir is SftpDirectory sftpDirectory && ReferenceEquals(_Adapter, sftpDirectory._Adapter))
        {
            string source = _Info.Path.TrimEnd('/');
            string destination = SftpAdapter._NormalizePath(sftpDirectory.Path, name).TrimEnd('/');
            if(source.Length == 0) { source = "/"; }
            if(destination.Length == 0) { destination = "/"; }

            bool isSelf = string.Equals(source, destination, StringComparison.Ordinal);
            bool isDescendant = source == "/" ? destination.StartsWith("/", StringComparison.Ordinal) : destination.StartsWith(source + "/", StringComparison.Ordinal);

            if(isSelf || isDescendant) { throw new InvalidOperationException("Cannot copy an SFTP directory to itself or one of its descendants."); }
        }

        return base.CopyToAsync(dir, name, overwrite, cancellationToken);
    }


    /// <inheritdoc />
    public override Task DownloadAsync(string localPath, bool overwrite = false, CancellationToken cancellationToken = default)
    {
        if(_Info.IsLink) { throw new NotSupportedException($"Recursive transfer of symbolic SFTP directory links is not supported: '{_Info.Path}'."); }

        return base.DownloadAsync(localPath, overwrite, cancellationToken);
    }


    /// <inheritdoc />
    public override async IAsyncEnumerable<IElement> EnumerateElementsAsync([EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        IReadOnlyList<_SftpElementInfo> elements = await _Adapter._GetListingAsync(_Info.Path, cancellationToken).ConfigureAwait(false);

        foreach(_SftpElementInfo i in elements)
        {
            cancellationToken.ThrowIfCancellationRequested();
            yield return _Adapter._CreateElement(i);
        }
    }


    /// <inheritdoc />
    public override async Task<IElement?> TryGetElementAsync(string path, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        _SftpElementInfo? info = await _Adapter._GetInfoAsync(_ResolveSftpPath(path), cancellationToken).ConfigureAwait(false);

        return info is null ? null : _Adapter._CreateElement(info.Value);
    }


    /// <inheritdoc />
    public override Task<IFile> CreateFileAsync(string path, Stream s, bool overwrite = false, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(s);
        if(!s.CanRead) { throw new ArgumentException("The source stream is not readable.", nameof(s)); }

        return _CreateFileCoreAsync(path, s, overwrite, cancellationToken);
    }


    /// <inheritdoc />
    public override async Task<IDirectory> CreateDirectoryAsync(string path, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        string remotePath = _ResolveSftpPath(path);
        await _Adapter._CreateDirectoryTreeAsync(remotePath, cancellationToken).ConfigureAwait(false);

        _SftpElementInfo? info = await _Adapter._GetInfoAsync(remotePath, cancellationToken).ConfigureAwait(false);
        if(info is null || !info.Value.IsDirectory) { throw new IOException($"SFTP directory '{remotePath}' could not be created."); }

        return new SftpDirectory(_Adapter, info.Value);
    }
}
