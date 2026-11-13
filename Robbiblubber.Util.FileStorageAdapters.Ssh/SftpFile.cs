namespace Robbiblubber.Util.FileStorageAdapters.Ssh;

using Robbiblubber.Util.FileStorageAdapters.Base;



/// <summary>This class represents a file accessed through SFTP.</summary>
public sealed class SftpFile: FileBase
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // private members                                                                                                  //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>The SFTP adapter that created this file.</summary>
    private readonly SftpAdapter _Adapter;

    /// <summary>The SFTP element info for this file.</summary>
    private readonly _SftpElementInfo _Info;



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // constructors                                                                                                     //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Creates a new instance of this class.</summary>
    /// <param name="adapter">The SFTP adapter that created this file.</param>
    /// <param name="info">The SFTP element info for this file.</param>
    internal SftpFile(SftpAdapter adapter, _SftpElementInfo info)
    {
        ArgumentNullException.ThrowIfNull(adapter);
        if(info.IsDirectory) { throw new ArgumentException("The SFTP element is not a file.", nameof(info)); }

        _Adapter = adapter;
        _Info = info;
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // public properties                                                                                                //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Gets the SFTP adapter that created this file.</summary>
    public SftpAdapter Adapter
    {
        get { return _Adapter; }
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // [override] FileBase                                                                                              //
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
        return _Adapter._DeleteFileAsync(_Info.Path, cancellationToken);
    }


    /// <inheritdoc />
    public override Task<IElement> CopyToAsync(IDirectory dir, string name, bool overwrite = false, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(dir);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        if(dir is SftpDirectory sftpDirectory && ReferenceEquals(_Adapter, sftpDirectory.Adapter) && string.Equals(_Info.Path, SftpAdapter._NormalizePath(sftpDirectory.Path, name), StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Cannot copy an SFTP file onto itself.");
        }

        return base.CopyToAsync(dir, name, overwrite, cancellationToken);
    }


    /// <inheritdoc />
    public override Task<Stream> ReadAsync(CancellationToken cancellationToken = default)
    {
        return _Adapter._OpenReadAsync(_Info.Path, cancellationToken);
    }
}
