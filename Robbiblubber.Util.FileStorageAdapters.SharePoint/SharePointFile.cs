namespace Robbiblubber.Util.FileStorageAdapters.SharePoint;

using Robbiblubber.Util.FileStorageAdapters.Base;



/// <summary>This class represents a file in a SharePoint document library.</summary>
public sealed class SharePointFile: FileBase
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // private members                                                                                                  //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>The SharePoint element info.</summary>
    private readonly _SharePointElementInfo _Info;



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // constructors                                                                                                     //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Creates a new instance of this class.</summary>
    /// <param name="adapter">The SharePoint adapter.</param>
    /// <param name="info">The SharePoint element info.</param>
    internal SharePointFile(SharePointAdapter adapter, _SharePointElementInfo info)
    {
        ArgumentNullException.ThrowIfNull(adapter);
        if(info.IsDirectory) { throw new ArgumentException("The SharePoint element is not a file.", nameof(info)); }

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
        get { return _Info.ContentType; }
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

        if(dir is SharePointDirectory destination && ReferenceEquals(_Adapter, destination._Adapter) && string.Equals(_Info.Path, SharePointAdapter._NormalizePath(destination.Path, name), StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Cannot copy a SharePoint file onto itself.");
        }

        return base.CopyToAsync(dir, name, overwrite, cancellationToken);
    }


    /// <inheritdoc />
    public override Task<Stream> ReadAsync(CancellationToken cancellationToken = default)
    {
        return _Adapter._OpenReadAsync(_Info.Id, cancellationToken);
    }
}
