namespace Robbiblubber.Util.FileStorageAdapters.Ssh;

using System.Runtime.CompilerServices;

using Robbiblubber.Util.FileStorageAdapters.Base;



/// <summary>This class represents a directory accessed through SSH commands.</summary>
public sealed class SshDirectory: DirectoryBase, IDirectory, IElement
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // private members                                                                                                  //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    // <summary>The SSH element information for the directory.</summary>
    /// <summary>The SSH element metadata.</summary>
    private readonly _SshElementInfo _Info;



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // constructors                                                                                                     //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Creates a new instance of this class.</summary>
    /// <param name="adapter">The SSH adapter used to access the directory.</param>
    /// <param name="info">The SSH element information for the directory.</param>
    internal SshDirectory(SshAdapter adapter, _SshElementInfo info)
    {
        ArgumentNullException.ThrowIfNull(adapter);
        if(!info.IsDirectory) { throw new ArgumentException("The SSH element is not a directory.", nameof(info)); }

        _Adapter = adapter;
        _Info = info;
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // internal properties                                                                                              //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Gets the SSH adapter used to access the directory.</summary>
    internal SshAdapter _Adapter
    {
        get; private set;
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // private methods                                                                                                  //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Resolves a relative or absolute path to an absolute path on the SSH server.</summary>
    /// <param name="path">The relative or absolute path to resolve.</param>
    /// <returns>Returns the absolute path on the SSH server.</returns>
    private string _ResolveSshPath(string path)
    {
        return SshAdapter._NormalizePath(_Info.Path, path);
    }


    /// <summary>Creates a new file in the directory.</summary>
    /// <param name="path">The relative or absolute path of the file to create.</param>
    /// <param name="stream">The stream containing the file data.</param>
    /// <param name="overwrite">Whether to overwrite the file if it already exists.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>Returns the created file.</returns>
    private async Task<IFile> _CreateFileCoreAsync(string path, Stream stream, bool overwrite, CancellationToken cancellationToken)
    {
        string remotePath = _ResolveSshPath(path);
        await _Adapter._WriteFileAsync(remotePath, stream, overwrite, cancellationToken).ConfigureAwait(false);

        _SshElementInfo? info = await _Adapter._GetInfoAsync(remotePath, cancellationToken).ConfigureAwait(false);
        if(info is null || info.Value.IsDirectory) { throw new IOException($"SSH file '{remotePath}' could not be created."); }

        return new SshFile(_Adapter, info.Value);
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
        if(directory is not SshDirectory sshDirectory || !ReferenceEquals(_Adapter, sshDirectory._Adapter)) { return Task.FromResult(false); }

        string source = _Info.Path.TrimEnd('/');
        string destination = sshDirectory._Info.Path.TrimEnd('/');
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
        if(_Info.Path == "/") { throw new InvalidOperationException("The SSH root directory cannot be deleted."); }

        string command = _SshPosixCommands.DeleteDirectory(_Info.Path, _Info.IsLink);
        _SshCommandResult result = await _Adapter._ExecuteCommandAsync(command, cancellationToken).ConfigureAwait(false);
        SshAdapter._EnsureSuccess(result, $"delete directory '{_Info.Path}'");
    }


    /// <inheritdoc />
    public override Task<IElement> CopyToAsync(IDirectory dir, string name, bool overwrite = false, CancellationToken cancellationToken = default)
    {
        if(_Info.IsLink) { throw new NotSupportedException($"Recursive transfer of symbolic SSH directory links is not supported: '{_Info.Path}'."); }

        return base.CopyToAsync(dir, name, overwrite, cancellationToken);
    }


    /// <inheritdoc />
    public override Task DownloadAsync(string localPath, bool overwrite = false, CancellationToken cancellationToken = default)
    {
        if(_Info.IsLink) { throw new NotSupportedException($"Recursive transfer of symbolic SSH directory links is not supported: '{_Info.Path}'."); }

        return base.DownloadAsync(localPath, overwrite, cancellationToken);
    }


    /// <inheritdoc />
    public override async IAsyncEnumerable<IElement> EnumerateElementsAsync([EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        IReadOnlyList<_SshElementInfo> elements = await _Adapter._GetListingAsync(_Info.Path, cancellationToken).ConfigureAwait(false);

        foreach(_SshElementInfo i in elements)
        {
            cancellationToken.ThrowIfCancellationRequested();
            yield return _Adapter._CreateElement(i);
        }
    }


    /// <inheritdoc />
    public override async Task<IElement?> TryGetElementAsync(string path, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        _SshElementInfo? info = await _Adapter._GetInfoAsync(_ResolveSshPath(path), cancellationToken).ConfigureAwait(false);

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
        string remotePath = _ResolveSshPath(path);
        string command = _SshPosixCommands.CreateDirectory(remotePath);

        _SshCommandResult result = await _Adapter._ExecuteCommandAsync(command, cancellationToken).ConfigureAwait(false);
        SshAdapter._EnsureSuccess(result, $"create directory '{remotePath}'");

        _SshElementInfo? info = await _Adapter._GetInfoAsync(remotePath, cancellationToken).ConfigureAwait(false);
        if(info is null || !info.Value.IsDirectory) { throw new IOException($"SSH directory '{remotePath}' could not be created."); }

        return new SshDirectory(_Adapter, info.Value);
    }
}
