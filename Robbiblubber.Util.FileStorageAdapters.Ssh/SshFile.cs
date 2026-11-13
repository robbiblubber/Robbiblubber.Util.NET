namespace Robbiblubber.Util.FileStorageAdapters.Ssh;

using Robbiblubber.Util.FileStorageAdapters.Base;



/// <summary>This class represents a file accessed through SSH commands.</summary>
public sealed class SshFile: FileBase, IFile, IElement
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // private members                                                                                                  //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>The SSH file metadata.</summary>
    private readonly _SshElementInfo _Info;



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // constructors                                                                                                     //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Creates a new instance of this class.</summary>
    /// <param name="adapter">The adapter that owns the element.</param>
    /// <param name="info">The element metadata.</param>
    internal SshFile(SshAdapter adapter, _SshElementInfo info)
    {
        ArgumentNullException.ThrowIfNull(adapter);
        if(info.IsDirectory) { throw new ArgumentException("The SSH element is not a file.", nameof(info)); }

        _Adapter = adapter;
        _Info = info;
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // internal properties                                                                                              //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Gets the SSH adapter that created this file.</summary>
    internal SshAdapter _Adapter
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
            string parentPath = SshAdapter._GetParentPath(_Info.Path);
            _SshElementInfo? info = _Adapter._GetInfo(parentPath);

            if(info is null || !info.Value.IsDirectory) { throw new DirectoryNotFoundException($"SSH directory '{parentPath}' was not found."); }

            return new SshDirectory(_Adapter, info.Value);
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
        _SshCommandResult result = await _Adapter._ExecuteCommandAsync(_SshPosixCommands.DeleteFile(_Info.Path), cancellationToken).ConfigureAwait(false);
        SshAdapter._EnsureSuccess(result, $"delete file '{_Info.Path}'");
    }


    /// <inheritdoc />
    public override Task<IElement> CopyToAsync(IDirectory dir, string name, bool overwrite = false, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(dir);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        if(dir is SshDirectory sshDirectory && ReferenceEquals(_Adapter, sshDirectory._Adapter) && string.Equals(_Info.Path, SshAdapter._NormalizePath(sshDirectory.Path, name), StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Cannot copy an SSH file onto itself.");
        }

        return base.CopyToAsync(dir, name, overwrite, cancellationToken);
    }


    /// <inheritdoc />
    public override Task<Stream> ReadAsync(CancellationToken cancellationToken = default)
    {
        return _Adapter._OpenReadAsync(_Info.Path, cancellationToken);
    }
}
