namespace Robbiblubber.Util.FileStorageAdapters.Ftp;

using System.Runtime.CompilerServices;

using Robbiblubber.Util.FileStorageAdapters.Base;



/// <summary>This class represents a directory on an FTP server.</summary>
public sealed class FtpDirectory: DirectoryBase, IDirectory, IElement
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // private members                                                                                                  //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>The metadata captured when this instance was created.</summary>
    private readonly _FtpElementInfo _Info;



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // constructors                                                                                                     //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Creates a new instance of this class.</summary>
    /// <param name="adapter">The adapter that owns the element.</param>
    /// <param name="info">The element metadata.</param>
    internal FtpDirectory(FtpAdapter adapter, _FtpElementInfo info)
    {
        ArgumentNullException.ThrowIfNull(adapter);
        if(!info.IsDirectory) { throw new ArgumentException("The FTP element is not a directory.", nameof(info)); }

        _Adapter = adapter;
        _Info = info;
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // internal properties                                                                                              //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Gets the adapter used by this directory.</summary>
    internal FtpAdapter _Adapter
    {
        get; private set;
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // private methods                                                                                                  //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Resolves the specified path relative to this directory.</summary>
    /// <param name="path">The absolute or relative path.</param>
    /// <returns>The normalized FTP path.</returns>
    private string _ResolveFtpPath(string path)
    {
        return FtpAdapter._NormalizePath(_Info.Path, path);
    }


    /// <summary>Uploads a readable stream while serializing this adapter's FTP connection.</summary>
    /// <param name="path">The destination path.</param>
    /// <param name="stream">The source stream.</param>
    /// <param name="overwrite">Whether an existing file may be overwritten.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>The uploaded file.</returns>
    /// <remarks>Standard FTP cannot atomically create a caller-named file only if absent. Other clients can race the existence check.</remarks>
    private async Task<IFile> _CreateFileCoreAsync(string path, Stream stream, bool overwrite, CancellationToken cancellationToken)
    {
        string remotePath = _ResolveFtpPath(path);

        await _Adapter._ExecuteStreamAsync(async (client, token) =>
        {
            bool directoryExists = await Task.Run(() => client.DirectoryExists(remotePath), CancellationToken.None).ConfigureAwait(false);
            if(directoryExists) { throw new IOException($"An FTP directory named '{remotePath}' already exists."); }

            bool fileExists = await Task.Run(() => client.FileExists(remotePath), CancellationToken.None).ConfigureAwait(false);
            if(fileExists && !overwrite) { throw new IOException($"FTP file '{remotePath}' already exists."); }

            token.ThrowIfCancellationRequested();
            await using Stream destination = await Task.Run(() => client.OpenWrite(remotePath), CancellationToken.None).ConfigureAwait(false);
            await stream.CopyToAsync(destination, token).ConfigureAwait(false);
            await destination.FlushAsync(token).ConfigureAwait(false);

            return true;
        }, cancellationToken).ConfigureAwait(false);

        _FtpElementInfo? info = await _Adapter._GetInfoAsync(remotePath, cancellationToken).ConfigureAwait(false);
        if(info is null || info.Value.IsDirectory) { throw new IOException($"FTP file '{remotePath}' could not be created."); }

        return new FtpFile(_Adapter, info.Value);
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // [override] ElementBase                                                                                           //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <inheritdoc />
    protected override Task<(IDirectory Directory, string Name)> _ResolvePathAsync(IElement element, string path, CancellationToken cancellationToken)
    {
        return _Adapter._ResolvePathAsync(element, path, cancellationToken);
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

            string parentPath = FtpAdapter._GetParentPath(_Info.Path);
            _FtpElementInfo? info = _Adapter._GetInfo(parentPath);

            if(info is null || !info.Value.IsDirectory) { throw new DirectoryNotFoundException($"FTP directory '{parentPath}' was not found."); }

            return new FtpDirectory(_Adapter, info.Value);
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
        get { return null; }
    }


    /// <inheritdoc />
    public override async Task DeleteAsync(CancellationToken cancellationToken = default)
    {
        if(_Info.Path == "/") { throw new InvalidOperationException("The FTP root directory cannot be deleted."); }

        await _Adapter._ExecuteAsync(client =>
        {
            if(_Info.IsLink)
            {
                client.DeleteFile(_Info.Path);
            }
            else { client.DeleteDirectory(_Info.Path); }

            return true;
        }, cancellationToken).ConfigureAwait(false);
    }


    /// <inheritdoc />
    public override Task<IElement> CopyToAsync(IDirectory dir, string name, bool overwrite = false, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(dir);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        if(_Info.IsLink) { throw new NotSupportedException($"Recursive transfer of symbolic FTP directory links is not supported: '{_Info.Path}'."); }

        if(dir is FtpDirectory ftpDirectory && ReferenceEquals(_Adapter, ftpDirectory._Adapter))
        {
            string source = _Info.Path.TrimEnd('/');
            string destination = FtpAdapter._NormalizePath(ftpDirectory.Path, name).TrimEnd('/');
            if(source.Length == 0) { source = "/"; }
            if(destination.Length == 0) { destination = "/"; }

            bool isSelf = string.Equals(source, destination, StringComparison.Ordinal);
            bool isDescendant = source == "/" ? destination.StartsWith("/", StringComparison.Ordinal) : destination.StartsWith(source + "/", StringComparison.Ordinal);

            if(isSelf || isDescendant) { throw new InvalidOperationException("Cannot copy an FTP directory to itself or one of its descendants."); }
        }

        return base.CopyToAsync(dir, name, overwrite, cancellationToken);
    }


    /// <inheritdoc />
    public override Task DownloadAsync(string localPath, bool overwrite = false, CancellationToken cancellationToken = default)
    {
        if(_Info.IsLink) { throw new NotSupportedException($"Recursive transfer of symbolic FTP directory links is not supported: '{_Info.Path}'."); }

        return base.DownloadAsync(localPath, overwrite, cancellationToken);
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // [override] DirectoryBase                                                                                         //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <inheritdoc />
    protected override Task<bool> _IsSelfOrDescendantAsync(IDirectory directory, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if(directory is not FtpDirectory ftpDirectory || !ReferenceEquals(_Adapter, ftpDirectory._Adapter))
        {
            return Task.FromResult(false);
        }

        string source = _Info.Path.TrimEnd('/');
        string destination = ftpDirectory._Info.Path.TrimEnd('/');
        if(source.Length == 0) { source = "/"; }
        if(destination.Length == 0) { destination = "/"; }

        bool isSelf = string.Equals(source, destination, StringComparison.Ordinal);
        bool isDescendant = source == "/" ? destination.StartsWith("/", StringComparison.Ordinal) : destination.StartsWith(source + "/", StringComparison.Ordinal);

        return Task.FromResult(isSelf || isDescendant);
    }


    /// <inheritdoc />
    public override async IAsyncEnumerable<IElement> EnumerateElementsAsync([EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        IReadOnlyList<_FtpElementInfo> elements = await _Adapter._GetListingAsync(_Info.Path, cancellationToken).ConfigureAwait(false);

        foreach(_FtpElementInfo i in elements)
        {
            cancellationToken.ThrowIfCancellationRequested();
            yield return _Adapter._CreateElement(i);
        }
    }


    /// <inheritdoc />
    public override async Task<IElement?> TryGetElementAsync(string path, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        _FtpElementInfo? info = await _Adapter._GetInfoAsync(_ResolveFtpPath(path), cancellationToken).ConfigureAwait(false);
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
        string remotePath = _ResolveFtpPath(path);

        await _Adapter._ExecuteAsync(client =>
        {
            if(client.FileExists(remotePath)) { throw new IOException($"An FTP file named '{remotePath}' already exists."); }

            if(!client.DirectoryExists(remotePath)) { client.CreateDirectory(remotePath); }
            return true;
        }, cancellationToken).ConfigureAwait(false);

        _FtpElementInfo? info = await _Adapter._GetInfoAsync(remotePath, cancellationToken).ConfigureAwait(false);
        if(info is null || !info.Value.IsDirectory) { throw new IOException($"FTP directory '{remotePath}' could not be created."); }

        return new FtpDirectory(_Adapter, info.Value);
    }
}
