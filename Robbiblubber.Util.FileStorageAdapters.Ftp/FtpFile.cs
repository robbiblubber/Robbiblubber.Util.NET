namespace Robbiblubber.Util.FileStorageAdapters.Ftp;

using Robbiblubber.Util.FileStorageAdapters.Base;



/// <summary>This class represents a file on an FTP server.</summary>
public sealed class FtpFile: FileBase, IFile, IElement
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // private members                                                                                                  //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>The adapter used to communicate with the FTP server.</summary>
    private readonly FtpAdapter _Adapter;

    /// <summary>The metadata captured when this instance was created.</summary>
    private readonly _FtpElementInfo _Info;



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // constructors                                                                                                     //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Creates a new instance of this class.</summary>
    /// <param name="adapter">The adapter that owns the element.</param>
    /// <param name="info">The element metadata.</param>
    internal FtpFile(FtpAdapter adapter, _FtpElementInfo info)
    {
        ArgumentNullException.ThrowIfNull(adapter);
        if(info.IsDirectory) { throw new ArgumentException("The FTP element is not a file.", nameof(info)); }

        _Adapter = adapter;
        _Info = info;
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // [override] ELementBase                                                                                           //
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
        get { return _Info.Size; }
    }


    /// <inheritdoc />
    public override IDirectory? Parent
    {
        get
        {
            string parentPath = FtpAdapter._GetParentPath(_Info.Path);
            _FtpElementInfo? info = _Adapter._GetInfo(parentPath);
            if(info is null || !info.Value.IsDirectory)
            {
                throw new DirectoryNotFoundException($"FTP directory '{parentPath}' was not found.");
            }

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
        await _Adapter._ExecuteAsync(client =>
        {
            client.DeleteFile(_Info.Path);
            return true;
        }, cancellationToken).ConfigureAwait(false);
    }


    /// <inheritdoc />
    public override async Task<IElement> CopyToAsync(IDirectory dir, string name, bool overwrite = false, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(dir);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        if(dir is FtpDirectory ftpDirectory &&
           ReferenceEquals(_Adapter, ftpDirectory._Adapter) &&
           string.Equals(_Info.Path,
                         FtpAdapter._NormalizePath(ftpDirectory.Path, name),
                         StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Cannot copy an FTP file onto itself.");
        }

        return await base.CopyToAsync(dir, name, overwrite, cancellationToken).ConfigureAwait(false);
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // [override] FileBase                                                                                              //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <inheritdoc />
    public override Task<Stream> ReadAsync(CancellationToken cancellationToken = default)
    {
        return _Adapter._OpenReadAsync(_Info.Path, cancellationToken);
    }
}
