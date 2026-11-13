namespace Robbiblubber.Util.FileStorageAdapters.LocalFileSystem;

using Robbiblubber.Util.FileStorageAdapters.Base;



/// <summary>This class represents a file in the local file system.</summary>
public sealed class LfsFile: FileBase, IFile, IElement
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // private members                                                                                                  //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>The immutable absolute file path.</summary>
    private readonly string _Path;



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // constructors                                                                                                     //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Creates a new instance of this class.</summary>
    /// <param name="path">The local file path.</param>
    /// <exception cref="FileNotFoundException">The specified file does not exist.</exception>
    internal LfsFile(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        _Path = System.IO.Path.GetFullPath(path);
        if(!_Info.Exists) { throw new FileNotFoundException($"File '{_Info.FullName.TrimEnd('\0')}' was not found.", _Info.FullName.TrimEnd('\0')); }
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // private properties                                                                                               //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Creates independent metadata for the current operation.</summary>
    private FileInfo _Info
    {
        get { return new FileInfo(_Path); }
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // [override] ElementBase                                                                                           //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <inheritdoc />
    public override string Name
    {
        get { return _Info.Name.TrimEnd('\0'); }
    }


    /// <inheritdoc />
    public override long Size
    {
        get { return _Info.Length; }
    }


    /// <inheritdoc />
    public override IDirectory? Parent
    {
        get
        {
            DirectoryInfo? parent = _Info.Directory;
            return parent is null ? null : new LfsDirectory(parent.FullName.TrimEnd('\0'));
        }
    }


    /// <inheritdoc />
    public override string Path
    {
        get { return _Info.FullName.TrimEnd('\0'); }
    }


    /// <inheritdoc />
    public override DateTimeOffset? CreatedAt
    {
        get { return new DateTimeOffset(_Info.CreationTimeUtc); }
    }


    /// <inheritdoc />
    public override DateTimeOffset? ModifiedAt
    {
        get { return new DateTimeOffset(_Info.LastWriteTimeUtc); }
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
        cancellationToken.ThrowIfCancellationRequested();

        _Info.Delete();

        return Task.CompletedTask;
    }


    /// <summary>Moves a local file using the native file operation when the destination is local.</summary>
    /// <param name="dir">The destination directory.</param>
    /// <param name="name">The destination name or relative path.</param>
    /// <param name="overwrite">Whether an existing destination file may be replaced.</param>
    /// <param name="cancellationToken">A cancellation token checked before the move.</param>
    /// <returns>The destination element.</returns>
    /// <remarks>Atomicity depends on the file system and volume boundary. Cross-adapter moves retain the base copy-and-delete behavior.</remarks>
    public override Task<IElement> MoveToAsync(IDirectory dir, string name, bool overwrite = false, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(dir);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        cancellationToken.ThrowIfCancellationRequested();
        if(dir is not LfsDirectory localDirectory) { return base.MoveToAsync(dir, name, overwrite, cancellationToken); }

        string destination = localDirectory._ResolveLocalPath(name);
        if(LfsDirectory._PathsEqual(_Path, destination)) { throw new InvalidOperationException("Cannot move a file onto itself."); }
        System.IO.File.Move(_Path, destination, overwrite);
        return Task.FromResult<IElement>(new LfsFile(destination));
    }


    /// <inheritdoc />
    public override async Task<IElement> CopyToAsync(IDirectory dir, string name, bool overwrite = false, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(dir);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        if((dir is LfsDirectory localDirectory) && LfsDirectory._PathsEqual(_Info.FullName.TrimEnd('\0'), localDirectory._ResolveLocalPath(name)))
        {
            throw new InvalidOperationException("Cannot copy a file onto itself.");
        }

        return await base.CopyToAsync(dir, name, overwrite, cancellationToken).ConfigureAwait(false);
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // [override] FileBase                                                                                              //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <inheritdoc />
    public override Task<Stream> ReadAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        Stream stream = new FileStream(_Info.FullName.TrimEnd('\0'), FileMode.Open, FileAccess.Read, FileShare.Read, bufferSize: 81920, useAsync: true);
        return Task.FromResult(stream);
    }
}
