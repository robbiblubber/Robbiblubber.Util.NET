namespace Robbiblubber.Util.FileStorageAdapters.LocalFileSystem;

using System.Runtime.CompilerServices;
using System.IO;
using Robbiblubber.Util.FileStorageAdapters.Base;
using Robbiblubber.Util.FileStorageAdapters.Internal;



/// <summary>This class represents a directory in the local file system.</summary>
public sealed class LfsDirectory: DirectoryBase, IDirectory, IElement
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // private members                                                                                                  //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>The immutable absolute directory path.</summary>
    private readonly string _Path;



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // constructors                                                                                                     //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Creates a new instance of this class.</summary>
    /// <param name="path">The local directory path.</param>
    /// <exception cref="DirectoryNotFoundException">The specified directory does not exist.</exception>
    internal LfsDirectory(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        _Path = System.IO.Path.GetFullPath(path);
        if(!_Info.Exists) { throw new DirectoryNotFoundException($"Directory '{_Info.FullName.TrimEnd('\0')}' was not found."); }
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // private properties                                                                                               //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Creates independent metadata for the current operation.</summary>
    private DirectoryInfo _Info
    {
        get { return new DirectoryInfo(_Path); }
    }


    /// <summary>Gets whether this directory is a symbolic link or junction.</summary>
    private bool _IsLink
    {
        get
        {
            DirectoryInfo info = _Info;
            return info.LinkTarget is not null || (info.Attributes & FileAttributes.ReparsePoint) != 0;
        }
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // internal properties                                                                                              //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Gets the native absolute path of this directory.</summary>
    internal string _FullPath
    {
        get { return _Info.FullName.TrimEnd('\0'); }
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // internal methods                                                                                                 //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Resolves the specified logical path to an absolute local path.</summary>
    /// <param name="path">The absolute or relative path.</param>
    /// <returns>The resolved absolute local path.</returns>
    internal string _ResolveLocalPath(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        string nativePath = path.Replace('/', System.IO.Path.DirectorySeparatorChar).Replace('\\', System.IO.Path.DirectorySeparatorChar);
        return System.IO.Path.GetFullPath(System.IO.Path.IsPathRooted(nativePath) ? nativePath : System.IO.Path.Combine(_Info.FullName.TrimEnd('\0'), nativePath));
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // internal static methods                                                                                          //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Checks whether two local paths identify the same path.</summary>
    /// <param name="first">The first path.</param>
    /// <param name="second">The second path.</param>
    /// <returns>Whether both paths identify the same normalized local path.</returns>
    internal static bool _PathsEqual(string first, string second)
    {
        string left = System.IO.Path.TrimEndingDirectorySeparator(System.IO.Path.GetFullPath(first));
        string right = System.IO.Path.TrimEndingDirectorySeparator(System.IO.Path.GetFullPath(second));

        return string.Equals(left, right, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // [override] ElementBase                                                                                           //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <inheritdoc />
    public override string Name
    {
        get { return _Info.Name; }
    }


    /// <inheritdoc />
    public override long Size
    {
        get
        {
            long size = 0;
            Stack<DirectoryInfo> pending = new();
            pending.Push(_Info);

            while(pending.Count > 0)
            {
                DirectoryInfo current = pending.Pop();

                foreach(FileInfo i in current.EnumerateFiles())
                {
                    size = checked(size + i.Length);
                }

                foreach(DirectoryInfo i in current.EnumerateDirectories())
                {
                    if((i.LinkTarget is null) && ((i.Attributes & FileAttributes.ReparsePoint) == 0)) { pending.Push(i); }
                }
            }

            return size;
        }
    }


    /// <inheritdoc />
    public override IDirectory? Parent
    {
        get
        {
            DirectoryInfo? parent = _Info.Parent;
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

        _Info.Delete(!_IsLink);

        return Task.CompletedTask;
    }


    /// <inheritdoc />
    public override Task<IElement> CopyToAsync(IDirectory dir, string name, bool overwrite = false, CancellationToken cancellationToken = default)
    {
        if(_IsLink) { throw new NotSupportedException($"Recursive transfer of symbolic directory links is not supported: '{_Info.FullName.TrimEnd('\0')}'."); }

        return base.CopyToAsync(dir, name, overwrite, cancellationToken);
    }


    /// <inheritdoc />
    public override Task DownloadAsync(string localPath, bool overwrite = false, CancellationToken cancellationToken = default)
    {
        if(_IsLink) { throw new NotSupportedException($"Recursive transfer of symbolic directory links is not supported: '{_Info.FullName.TrimEnd('\0')}'."); }

        return base.DownloadAsync(localPath, overwrite, cancellationToken);
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // [override] DirectoryBase                                                                                         //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <inheritdoc />
    protected override bool _Matches(string name, string filter)
    {
        return System.IO.Enumeration.FileSystemName.MatchesSimpleExpression(filter, name, ignoreCase: OperatingSystem.IsWindows());
    }


    /// <inheritdoc />
    protected override Task<bool> _IsSelfOrDescendantAsync(IDirectory directory, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if(directory is not LfsDirectory localDirectory) { return Task.FromResult(false); }

        string relativePath = System.IO.Path.GetRelativePath(_Info.FullName.TrimEnd('\0'), localDirectory._Info.FullName.TrimEnd('\0'));

        bool isSelf = (relativePath == ".");
        bool isDescendant = ((!System.IO.Path.IsPathRooted(relativePath)) &&
                            (relativePath != "..") &&
                            (!relativePath.StartsWith(".." + System.IO.Path.DirectorySeparatorChar, StringComparison.Ordinal)) &&
                            (!relativePath.StartsWith(".." + System.IO.Path.AltDirectorySeparatorChar, StringComparison.Ordinal)));

        return Task.FromResult(isSelf || isDescendant);
    }


    /// <inheritdoc />
    public override async IAsyncEnumerable<IElement> EnumerateElementsAsync([EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        await Task.CompletedTask.ConfigureAwait(false);

        foreach(FileSystemInfo i in _Info.EnumerateFileSystemInfos())
        {
            cancellationToken.ThrowIfCancellationRequested();
            if(i.Name.TrimEnd('\0') == "." || i.Name.TrimEnd('\0') == "..") { continue; }

            yield return i switch
            {
                DirectoryInfo directory => new LfsDirectory(directory.FullName.TrimEnd('\0')),
                FileInfo file => new LfsFile(file.FullName.TrimEnd('\0')),
                _ => throw new IOException($"Unsupported local file-system element '{i.FullName.TrimEnd('\0')}'.")
            };

        }
    }


    /// <inheritdoc />
    public override Task<IElement?> TryGetElementAsync(string path, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        string localPath = _ResolveLocalPath(path);

        if(Directory.Exists(localPath)) { return Task.FromResult<IElement?>(new LfsDirectory(localPath)); }
        if(File.Exists(localPath)) { return Task.FromResult<IElement?>(new LfsFile(localPath)); }

        return Task.FromResult<IElement?>(null);
    }


    /// <inheritdoc />
    public override async Task<IFile> CreateFileAsync(string path, Stream s, bool overwrite = false, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(s);
        if(!s.CanRead) { throw new ArgumentException("The source stream is not readable.", nameof(s)); }
        cancellationToken.ThrowIfCancellationRequested();

        string localPath = _ResolveLocalPath(path);
        await _LocalFileWriter._WriteAsync(localPath, (destination, token) => s.CopyToAsync(destination, token), overwrite, cancellationToken).ConfigureAwait(false);

        return new LfsFile(localPath);
    }


    /// <inheritdoc />
    public override Task<IDirectory> CreateDirectoryAsync(string path, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        DirectoryInfo directory = Directory.CreateDirectory(_ResolveLocalPath(path));

        return Task.FromResult<IDirectory>(new LfsDirectory(directory.FullName.TrimEnd('\0')));
    }
}
