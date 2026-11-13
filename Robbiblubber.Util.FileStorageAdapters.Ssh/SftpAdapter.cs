using Robbiblubber.Util.FileStorageAdapters.Internal;

namespace Robbiblubber.Util.FileStorageAdapters.Ssh;

using System.Text;

using Renci.SshNet;
using Renci.SshNet.Common;
using Renci.SshNet.Sftp;



/// <summary>This class provides an adapter for file systems exposed through SFTP.</summary>
public sealed class SftpAdapter: IAdapter, IDisposable, IAsyncDisposable
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // private members                                                                                                  //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>The SFTP client used to communicate with the remote server.</summary>
    private SftpClient? _Client;

    /// <summary>A semaphore used to synchronize access to the SFTP client.</summary>
    private readonly SemaphoreSlim _Gate = new(1, 1);

    /// <summary>Coordinates closing with active client access.</summary>
    private readonly _AdapterLifetime _Lifetime = new();



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // constructors                                                                                                     //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Creates a new SFTP adapter using password authentication.</summary>
    /// <param name="host">The host name or IP address of the SFTP server.</param>
    /// <param name="username">The username for authentication.</param>
    /// <param name="password">The password for authentication.</param>
    public SftpAdapter(string host, string username, string password): this(host, 22, username, password, null)
    {}


    /// <summary>Creates a new SFTP adapter using password authentication.</summary>
    /// <param name="host">The host name or IP address of the SFTP server.</param>
    /// <param name="port">The port number of the SFTP server.</param>
    /// <param name="username">The username for authentication.</param>
    /// <param name="password">The password for authentication.</param>
    public SftpAdapter(string host, int port, string username, string password): this(host, port, username, password, null)
    {}


    /// <summary>Creates a new SFTP adapter.</summary>
    /// <param name="host">The host name or IP address of the SFTP server.</param>
    /// <param name="username">The username for authentication.</param>
    /// <param name="password">The password for authentication.</param>
    /// <param name="options">The options for configuring the SFTP adapter.</param>
    public SftpAdapter(string host, string username, string? password, SftpAdapterOptions options): this(host, 22, username, password, options)
    {}


    /// <summary>Creates a new SFTP adapter.</summary>
    /// <param name="host">The host name or IP address of the SFTP server.</param>
    /// <param name="port">The port number of the SFTP server.</param>
    /// <param name="username">The username for authentication.</param>
    /// <param name="password">The password for authentication.</param>
    /// <param name="options">The options for configuring the SFTP adapter.</param>
    public SftpAdapter(string host, int port, string username, string? password, SftpAdapterOptions? options)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(host);
        ArgumentException.ThrowIfNullOrWhiteSpace(username);
        if(port is < 1 or > 65535) { throw new ArgumentOutOfRangeException(nameof(port)); }

        options ??= new SftpAdapterOptions();

        _ValidateTimeout(options.ConnectTimeout, nameof(options.ConnectTimeout));
        _ValidateTimeout(options.OperationTimeout, nameof(options.OperationTimeout));
        _ValidateTimeout(options.KeepAliveInterval, nameof(options.KeepAliveInterval));
        if(options.BufferSize == 0) { throw new ArgumentOutOfRangeException(nameof(options.BufferSize)); }

        _Password = password;
        _PrivateKeyPath = options.PrivateKeyPath;
        _PrivateKeyPassphrase = options.PrivateKeyPassphrase;
        _HostKeyFingerprint = options.HostKeyFingerprint;
        _ConnectTimeout = options.ConnectTimeout;
        _OperationTimeout = options.OperationTimeout;
        _KeepAliveInterval = options.KeepAliveInterval;
        _BufferSize = options.BufferSize;
        _Encoding = options.Encoding ?? throw new ArgumentNullException(nameof(options.Encoding));

        List<AuthenticationMethod> authentication = new();
        if(password is not null) { authentication.Add(new PasswordAuthenticationMethod(username, password)); }

        if(options.PrivateKeyPath is not null)
        {
            if(string.IsNullOrWhiteSpace(options.PrivateKeyPath)) { throw new ArgumentException("The private-key path must not be empty.", nameof(options)); }

            PrivateKeyFile key = options.PrivateKeyPassphrase is null ? new PrivateKeyFile(options.PrivateKeyPath) : new PrivateKeyFile(options.PrivateKeyPath, options.PrivateKeyPassphrase);
            authentication.Add(new PrivateKeyAuthenticationMethod(username, key));
        }

        if(authentication.Count == 0) { throw new ArgumentException("Password or private-key authentication must be configured.", nameof(password)); }

        ConnectionInfo connectionInfo = new(host, port, username, authentication.ToArray()) { Encoding = _Encoding };
        _Host = connectionInfo.Host;
        _Port = connectionInfo.Port;
        _UserName = connectionInfo.Username;

        if(options.ConnectTimeout is TimeSpan connectTimeout) { connectionInfo.Timeout = connectTimeout; }

        SftpClient client = new(connectionInfo);
        if(options.OperationTimeout is TimeSpan operationTimeout) { client.OperationTimeout = operationTimeout; }
        if(options.KeepAliveInterval is TimeSpan keepAliveInterval) { client.KeepAliveInterval = keepAliveInterval; }
        if(options.BufferSize is uint bufferSize) { client.BufferSize = bufferSize; }

        string? expectedFingerprint = _NormalizeFingerprint(options.HostKeyFingerprint);
        if(expectedFingerprint is not null)
        {
            client.HostKeyReceived += (_, e) => { e.CanTrust = string.Equals(expectedFingerprint, _NormalizeFingerprint(e.FingerPrintSHA256), StringComparison.Ordinal); };
        }

        try
        {
            client.ConnectAsync(CancellationToken.None).GetAwaiter().GetResult();
            _Client = client;
            _WorkingDirectory = _NormalizePath("/", client.WorkingDirectory);
        }
        catch { client.Dispose(); throw; }
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // public static methods                                                                                            //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Opens an SFTP directory using password authentication.</summary>
    /// <param name="host">The hostname of the SFTP server.</param>
    /// <param name="username">The username for authentication.</param>
    /// <param name="password">The password for authentication.</param>
    /// <param name="path">The path of the directory to open.</param>
    /// <returns>Returns an <see cref="IDirectory"/> representing the opened SFTP directory.</returns>
    public static IDirectory Open(string host, string username, string password, string path = ".")
    {
        return new SftpAdapter(host, username, password).OpenDirectory(path);
    }


    /// <summary>Opens an SFTP directory using password authentication.</summary>
    /// <param name="host">The hostname of the SFTP server.</param>
    /// <param name="port">The port of the SFTP server.</param>
    /// <param name="username">The username for authentication.</param>
    /// <param name="password">The password for authentication.</param>
    /// <param name="path">The path of the directory to open.</param>
    /// <returns>Returns an <see cref="IDirectory"/> representing the opened SFTP directory.</returns>
    public static IDirectory Open(string host, int port, string username, string password, string path = ".")
    {
        return new SftpAdapter(host, port, username, password).OpenDirectory(path);
    }


    /// <summary>Opens an SFTP directory using the specified connection options.</summary>
    /// <param name="host">The hostname of the SFTP server.</param>
    /// <param name="port">The port of the SFTP server.</param>
    /// <param name="username">The username for authentication.</param>
    /// <param name="password">The password for authentication.</param>
    /// <param name="options">The connection options for the SFTP adapter.</param>
    /// <param name="path">The path of the directory to open.</param>
    /// <returns>Returns an <see cref="IDirectory"/> representing the opened SFTP directory.</returns>
    public static IDirectory Open(string host, int port, string username, string? password, SftpAdapterOptions options, string path = ".")
    {
        return new SftpAdapter(host, port, username, password, options).OpenDirectory(path);
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // internal properties                                                                                              //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Gets the host name of the SFTP server.</summary>
    internal string _Host
    {
        get;
    }


    /// <summary>Gets the port number of the SFTP server.</summary>
    internal int _Port
    {
        get;
    }


    /// <summary>Gets the username used for authentication.</summary>
    internal string _UserName
    {
        get;
    }


    /// <summary>Gets the working directory of the SFTP client.</summary>
    internal string _WorkingDirectory
    {
        get; private set;
    }


    /// <summary>Gets the password used for authentication, if any.</summary>
    internal string? _Password
    {
        get; private set;
    }


    /// <summary>Gets the path to the private key file used for authentication, if any.</summary>
    internal string? _PrivateKeyPath
    {
        get; private set;
    }


    /// <summary>Gets the passphrase for the private key file, if any.</summary>
    internal string? _PrivateKeyPassphrase
    {
        get; private set;
    }


    /// <summary>Gets the host key fingerprint of the SFTP server, if any.</summary>
    internal string? _HostKeyFingerprint
    {
        get; private set;
    }


    /// <summary>Gets the connection timeout for the SFTP client, if any.</summary>
    internal TimeSpan? _ConnectTimeout
    {
        get; private set;
    }


    /// <summary>Gets the operation timeout for the SFTP client, if any.</summary>
    internal TimeSpan? _OperationTimeout
    {
        get; private set;
    }


    /// <summary>Gets the keep-alive interval for the SFTP client, if any.</summary>
    internal TimeSpan? _KeepAliveInterval
    {
        get; private set;
    }


    /// <summary>Gets the buffer size for the SFTP client, if any.</summary>
    internal uint? _BufferSize
    {
        get; private set;
    }


    /// <summary>Gets the encoding used for file names and paths.</summary>
    internal Encoding _Encoding
    {
        get; private set;
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // internal static methods                                                                                          //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Normalizes a path relative to a base path.</summary>
    /// <param name="basePath">The base path to normalize against.</param>
    /// <param name="path">The path to normalize.</param>
    /// <returns>Returns the normalized path.</returns>
    internal static string _NormalizePath(string basePath, string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(basePath);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        string normalizedBase = basePath.Replace('\\', '/');
        string normalizedPath = path.Replace('\\', '/');
        List<string> parts = new();

        if(!normalizedPath.StartsWith('/'))
        {
            foreach(string i in normalizedBase.Split('/', StringSplitOptions.RemoveEmptyEntries))
            {
                if(i == ".") { continue; }
                if(i == "..")
                {
                    if(parts.Count > 0) { parts.RemoveAt(parts.Count - 1); }
                    continue;
                }
                parts.Add(i);
            }
        }

        foreach(string i in normalizedPath.Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            if(i == ".") { continue; }
            if(i == "..")
            {
                if(parts.Count > 0) { parts.RemoveAt(parts.Count - 1); }
                continue;
            }
            parts.Add(i);
        }

        return parts.Count == 0 ? "/" : "/" + string.Join("/", parts);
    }


    /// <summary>Gets the parent path of a given path.</summary>
    /// <param name="path">The path to get the parent of.</param>
    /// <returns>Returns the parent path.</returns>
    internal static string _GetParentPath(string path)
    {
        string normalized = _NormalizePath("/", path);
        if(normalized == "/") { return "/"; }
        int separator = normalized.LastIndexOf('/');

        return separator <= 0 ? "/" : normalized[..separator];
    }


    /// <summary>Gets the name of the last segment of a given path.</summary>
    /// <param name="path">The path to get the name of.</param>
    /// <returns>Returns the name of the last segment of the path.</returns>
    internal static string _GetName(string path)
    {
        string normalized = _NormalizePath("/", path);
        if(normalized == "/") { return "/"; }

        return normalized[(normalized.LastIndexOf('/') + 1)..];
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // internal methods                                                                                                 //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Resolves a path relative to an element and returns the parent directory and name of the final segment.</summary>
    /// <param name="element">The element to resolve the path relative to.</param>
    /// <param name="path">The path to resolve.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>Returns a tuple containing the parent directory and the name of the final segment.</returns>
    internal async Task<(IDirectory Directory, string Name)> _ResolvePathAsync(IElement element, string path, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(element);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        string normalizedInput = path.Replace('\\', '/');
        string trimmed = normalizedInput.TrimEnd('/');
        if(trimmed.Length == 0) { throw new ArgumentException("The path does not contain an element name.", nameof(path)); }

        string finalSegment = trimmed[(trimmed.LastIndexOf('/') + 1)..];
        if(finalSegment is "." or "..") { throw new ArgumentException("The path must end with an element name.", nameof(path)); }

        string basePath = element is IDirectory ? element.Path : _GetParentPath(element.Path);
        string destinationPath = _NormalizePath(basePath, normalizedInput);
        string parentPath = _GetParentPath(destinationPath);

        _SftpElementInfo? parentInfo = await _GetInfoAsync(parentPath, cancellationToken).ConfigureAwait(false);
        if(parentInfo is null || !parentInfo.Value.IsDirectory) { throw new DirectoryNotFoundException($"SFTP directory '{parentPath}' was not found."); }

        return (new SftpDirectory(this, parentInfo.Value), _GetName(destinationPath));
    }


    /// <summary>Gets information about an SFTP element at a given path.</summary>
    /// <param name="path">The path of the SFTP element.</param>
    /// <returns>Returns information about the SFTP element, or null if it does not exist.</returns>
    internal _SftpElementInfo? _GetInfo(string path)
    {
        return _GetInfoAsync(path, CancellationToken.None).GetAwaiter().GetResult();
    }


    /// <summary>Gets information about an SFTP element at a given path asynchronously.</summary>
    /// <param name="path">The path of the SFTP element.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>Returns information about the SFTP element, or null if it does not exist.</returns>
    internal async Task<_SftpElementInfo?> _GetInfoAsync(string path, CancellationToken cancellationToken)
    {
        string normalized = _NormalizePath("/", path);
        return await _ExecuteAsync<_SftpElementInfo?>(async (client, token) =>
            {
                ISftpFile? file = await _TryGetCoreAsync(client, normalized, token).ConfigureAwait(false);
                return file is null ? null : await _FromFileAsync(client, normalized, file, token).ConfigureAwait(false);
            }, cancellationToken).ConfigureAwait(false);
    }


    /// <summary>Gets a listing of SFTP elements in a directory at a given path asynchronously.</summary>
    /// <param name="path">The path of the SFTP directory.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>Returns a read-only list of SFTP element information.</returns>
    internal async Task<IReadOnlyList<_SftpElementInfo>> _GetListingAsync(string path, CancellationToken cancellationToken)
    {
        string normalized = _NormalizePath("/", path);
        return await _ExecuteAsync<IReadOnlyList<_SftpElementInfo>>(async (client, token) =>
            {
                List<_SftpElementInfo> result = new();
                await foreach(ISftpFile i in client.ListDirectoryAsync(normalized, token).WithCancellation(token).ConfigureAwait(false))
                {
                    if(i.Name is "." or "..") { continue; }
                    string itemPath = _NormalizePath(normalized, i.Name);
                    result.Add(await _FromFileAsync(client, itemPath, i, token).ConfigureAwait(false));
                }
                return result;
            }, cancellationToken).ConfigureAwait(false);
    }


    /// <summary>Gets the total size of a directory at a given path.</summary>
    /// <param name="path">The path of the SFTP directory.</param>
    /// <param name="isLink">A value indicating whether the directory is a symbolic link.</param>
    /// <returns>Returns the total size of the directory.</returns>
    internal long _GetDirectorySize(string path, bool isLink)
    {
        if(isLink) { return 0; }

        string normalized = _NormalizePath("/", path);
        return _ExecuteAsync((client, token) => _GetDirectorySizeCoreAsync(client, normalized, token), CancellationToken.None).GetAwaiter().GetResult();
    }


    /// <summary>Creates an SFTP element from the given information.</summary>
    /// <param name="info">The SFTP element information.</param>
    /// <returns>Returns the created SFTP element.</returns>
    internal IElement _CreateElement(_SftpElementInfo info)
    {
        return info.IsDirectory ? new SftpDirectory(this, info) : new SftpFile(this, info);
    }


    /// <summary>Opens a read-only stream for an SFTP file at a given path asynchronously.</summary>
    /// <param name="path">The path of the SFTP file.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>Returns a read-only stream for the SFTP file.</returns>
    internal async Task<Stream> _OpenReadAsync(string path, CancellationToken cancellationToken)
    {
        await _Gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            SftpClient client = _GetClient();
            string normalized = _NormalizePath("/", path);
            return await _BufferedReadStream.CreateAsync(async token =>
                await client.OpenAsync(normalized, FileMode.Open, FileAccess.Read, token).ConfigureAwait(false),
                cancellationToken).ConfigureAwait(false);
        }
        finally { _Gate.Release(); }
    }


    /// <summary>Writes a file to the SFTP server asynchronously.</summary>
    /// <param name="path">The path of the SFTP file.</param>
    /// <param name="source">The source stream containing the file data.</param>
    /// <param name="overwrite">A value indicating whether to overwrite the file if it exists.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>Returns a task representing the asynchronous operation.</returns>
    /// <remarks>Overwrite uploads are staged in the destination directory and published using the server's POSIX rename extension. Servers without this extension cannot perform overwrite uploads. Cancellation is checked before publication; an in-flight rename is awaited and may complete successfully. Temporary-file cleanup is best effort after failure. Existing ownership, permissions and ACLs are not copied to the replacement.</remarks>
    internal async Task _WriteFileAsync(string path, Stream source, bool overwrite, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(source);
        if(!source.CanRead) { throw new ArgumentException("The source stream is not readable.", nameof(source)); }

        string normalized = _NormalizePath("/", path);
        await _ExecuteAsync(async (client, token) =>
            {
                ISftpFile? existing = await _TryGetCoreAsync(client, normalized, token).ConfigureAwait(false);
                if(existing is not null)
                {
                    bool isDirectory = await _IsDirectoryAsync(client, normalized, existing, token).ConfigureAwait(false);
                    if(isDirectory) { throw new IOException($"An SFTP directory named '{normalized}' already exists."); }
                    if(!overwrite) { throw new IOException($"SFTP file '{normalized}' already exists."); }
                }

                if(!overwrite)
                {
                    await using Stream destination = await client.OpenAsync(normalized, FileMode.CreateNew, FileAccess.Write, token).ConfigureAwait(false);
                    await source.CopyToAsync(destination, token).ConfigureAwait(false);
                    await destination.FlushAsync(token).ConfigureAwait(false);
                    return true;
                }

                string temporaryPath = _NormalizePath(_GetParentPath(normalized), ".rush." + Guid.NewGuid().ToString("N"));
                bool temporaryCreated = false;
                try
                {
                    await using(Stream destination = await client.OpenAsync(temporaryPath, FileMode.CreateNew, FileAccess.Write, token).ConfigureAwait(false))
                    {
                        temporaryCreated = true;
                        await source.CopyToAsync(destination, token).ConfigureAwait(false);
                        await destination.FlushAsync(token).ConfigureAwait(false);
                    }

                    // The POSIX overload is synchronous. Keep the client gate until the rename has settled.
                    await Task.Run(() =>
                        {
                            token.ThrowIfCancellationRequested();
                            client.RenameFile(temporaryPath, normalized, isPosix: true);
                        }, CancellationToken.None).ConfigureAwait(false);
                    temporaryCreated = false;
                    return true;
                }
                finally
                {
                    if(temporaryCreated)
                    {
                        try { await client.DeleteFileAsync(temporaryPath, CancellationToken.None).ConfigureAwait(false); }
                        catch(Exception)
                        {
                            // Preserve the original failure if the connection no longer permits cleanup.
                        }
                    }
                }
            }, cancellationToken).ConfigureAwait(false);
    }


    /// <summary>Creates a directory tree at a given path asynchronously.</summary>
    /// <param name="path">The path of the directory tree to create.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>Returns a task representing the asynchronous operation.</returns>
    internal async Task _CreateDirectoryTreeAsync(string path, CancellationToken cancellationToken)
    {
        string normalized = _NormalizePath("/", path);
        await _ExecuteAsync(async (client, token) =>
            {
                string current = string.Empty;
                foreach(string segment in normalized.Split('/', StringSplitOptions.RemoveEmptyEntries))
                {
                    current += "/" + segment;
                    ISftpFile? existing = await _TryGetCoreAsync(client, current, token).ConfigureAwait(false);
                    if(existing is null)
                    {
                        try
                        {
                            await client.CreateDirectoryAsync(current, token).ConfigureAwait(false);
                        }
                        catch(SshException) when(!token.IsCancellationRequested)
                        {
                            ISftpFile? concurrent = await _TryGetCoreAsync(client, current, token).ConfigureAwait(false);
                            if(concurrent is null || !await _IsDirectoryAsync(client, current, concurrent, token).ConfigureAwait(false)) { throw; }
                        }
                    }
                    else if(!await _IsDirectoryAsync(client, current, existing, token).ConfigureAwait(false))
                    {
                        throw new IOException($"An SFTP file named '{current}' already exists.");
                    }
                }
                return true;
            }, cancellationToken).ConfigureAwait(false);
    }


    /// <summary>Deletes a file at a given path asynchronously.</summary>
    /// <param name="path">The path of the SFTP file to delete.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>Returns a task representing the asynchronous operation.</returns>
    internal async Task _DeleteFileAsync(string path, CancellationToken cancellationToken)
    {
        string normalized = _NormalizePath("/", path);
        await _ExecuteAsync(async (client, token) =>
            {
                await client.DeleteFileAsync(normalized, token).ConfigureAwait(false);
                return true;
            }, cancellationToken).ConfigureAwait(false);
    }


    /// <summary>Deletes a directory at a given path asynchronously.</summary>
    /// <param name="path">The path of the SFTP directory to delete.</param>
    /// <param name="isLink">A value indicating whether the directory is a symbolic link.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>Returns a task representing the asynchronous operation.</returns>
    internal async Task _DeleteDirectoryAsync(string path, bool isLink, CancellationToken cancellationToken)
    {
        string normalized = _NormalizePath("/", path);
        if(normalized == "/") { throw new InvalidOperationException("The SFTP root directory cannot be deleted."); }

        await _ExecuteAsync(
            async (client, token) =>
            {
                if(isLink) { await client.DeleteFileAsync(normalized, token).ConfigureAwait(false); }
                else { await _DeleteDirectoryCoreAsync(client, normalized, token).ConfigureAwait(false); }
                return true;
            }, cancellationToken).ConfigureAwait(false);
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // private static methods                                                                                           //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Attempts to get an SFTP file at a given path asynchronously.</summary>
    /// <param name="client">The SFTP client.</param>
    /// <param name="path">The path of the SFTP file to get.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>Returns a task representing the asynchronous operation, containing the SFTP file if it exists, or null if it does not.</returns>
    private static async Task<ISftpFile?> _TryGetCoreAsync(SftpClient client, string path, CancellationToken cancellationToken)
    {
        try { return await client.GetAsync(path, cancellationToken).ConfigureAwait(false); }
        catch(SftpPathNotFoundException) { return null; }
    }


    /// <summary>Determines whether an SFTP file is a directory asynchronously.</summary>
    /// <param name="client">The SFTP client.</param>
    /// <param name="path">The path of the SFTP file.</param>
    /// <param name="file">The SFTP file.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>Returns a task representing the asynchronous operation, containing a value indicating whether the SFTP file is a directory.</returns>
    private static async Task<bool> _IsDirectoryAsync(SftpClient client, string path, ISftpFile file, CancellationToken cancellationToken)
    {
        if(file.IsDirectory) { return true; }
        if(!file.IsSymbolicLink) { return false; }

        try
        {
            SftpFileAttributes attributes = await client.GetAttributesAsync(path, cancellationToken).ConfigureAwait(false);
            return attributes.IsDirectory;
        }
        catch(SftpPathNotFoundException) { return false; }
        catch(SftpPermissionDeniedException) { return false; }
    }


    /// <summary>Creates an <see cref="_SftpElementInfo"/> from an SFTP file asynchronously.</summary>
    /// <param name="client">The SFTP client.</param>
    /// <param name="path">The path of the SFTP file.</param>
    /// <param name="file">The SFTP file.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>Returns a task representing the asynchronous operation, containing the created <see cref="_SftpElementInfo"/>.</returns>
    private static async Task<_SftpElementInfo> _FromFileAsync(SftpClient client, string path, ISftpFile file, CancellationToken cancellationToken)
    {
        bool isDirectory = await _IsDirectoryAsync(client, path, file, cancellationToken).ConfigureAwait(false);
        DateTimeOffset? modifiedAt = file.LastWriteTimeUtc == DateTime.MinValue ? null : new DateTimeOffset(DateTime.SpecifyKind(file.LastWriteTimeUtc, DateTimeKind.Utc));

        return new _SftpElementInfo(_GetName(path), path, isDirectory, file.IsSymbolicLink, isDirectory ? 0 : Math.Max(0, file.Length), modifiedAt);
    }


    /// <summary>Calculates the total size of a directory at a given path asynchronously.</summary>
    /// <param name="client">The SFTP client.</param>
    /// <param name="path">The path of the directory.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>Returns a task representing the asynchronous operation, containing the total size of the directory.</returns>
    private static async Task<long> _GetDirectorySizeCoreAsync(SftpClient client, string path, CancellationToken cancellationToken)
    {
        long size = 0;
        Stack<string> pending = new();
        pending.Push(path);

        while(pending.Count > 0)
        {
            string current = pending.Pop();
            await foreach(ISftpFile i in client.ListDirectoryAsync(current, cancellationToken).WithCancellation(cancellationToken).ConfigureAwait(false))
            {
                if(i.Name is "." or ".." || i.IsSymbolicLink) { continue; }
                if(i.IsDirectory) { pending.Push(_NormalizePath(current, i.Name)); }
                else if(i.IsRegularFile) { size = checked(size + Math.Max(0, i.Length)); }
            }
        }

        return size;
    }


    /// <summary>Deletes a directory and its contents at a given path asynchronously.</summary>
    /// <param name="client">The SFTP client.</param>
    /// <param name="path">The path of the directory.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>Returns a task representing the asynchronous operation.</returns>
    private static async Task _DeleteDirectoryCoreAsync(SftpClient client, string path, CancellationToken cancellationToken)
    {
        List<ISftpFile> children = new();
        await foreach(ISftpFile i in client.ListDirectoryAsync(path, cancellationToken).WithCancellation(cancellationToken).ConfigureAwait(false))
        {
            if(i.Name is not "." and not "..") { children.Add(i); }
        }

        foreach(ISftpFile i in children)
        {
            string childPath = _NormalizePath(path, i.Name);
            if(i.IsDirectory && !i.IsSymbolicLink)
            {
                await _DeleteDirectoryCoreAsync(client, childPath, cancellationToken).ConfigureAwait(false);
            }
            else { await client.DeleteFileAsync(childPath, cancellationToken).ConfigureAwait(false); }
        }

        await client.DeleteDirectoryAsync(path, cancellationToken).ConfigureAwait(false);
    }


    /// <summary>Validates a timeout value.</summary>
    /// <param name="value">The timeout value to validate.</param>
    /// <param name="name">The name of the parameter.</param>
    private static void _ValidateTimeout(TimeSpan? value, string name)
    {
        if(value is not TimeSpan timeout) { return; }
        double milliseconds = timeout.TotalMilliseconds;

        if(double.IsNaN(milliseconds) || double.IsInfinity(milliseconds) || milliseconds <= 0 || milliseconds > int.MaxValue)
        {
            throw new ArgumentOutOfRangeException(name, value, "The timeout must be greater than zero and no greater than Int32.MaxValue milliseconds.");
        }
    }


    /// <summary>Normalizes a host key fingerprint.</summary>
    /// <param name="value">The host key fingerprint to normalize.</param>
    /// <returns>The normalized host key fingerprint.</returns>
    private static string? _NormalizeFingerprint(string? value)
    {
        if(value is null) { return null; }
        string normalized = value.Trim();

        if(normalized.Length == 0) { throw new ArgumentException("The host-key fingerprint must not be empty.", nameof(value)); }

        return normalized.StartsWith("SHA256:", StringComparison.OrdinalIgnoreCase) ? normalized[7..] : normalized;
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // private methods                                                                                                  //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Gets the SFTP client.</summary>
    /// <returns>The SFTP client.</returns>
    private SftpClient _GetClient()
    {
        _Lifetime.ThrowIfClosing(this);
        if(_Client is null) { throw new ObjectDisposedException(nameof(SftpAdapter)); }
        return _Client;
    }


    /// <summary>Executes an operation on the SFTP client asynchronously.</summary>
    /// <param name="operation">The operation to execute.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>The result of the operation.</returns>
    /// <typeparam name="T">The type of operation result.</typeparam>
    private async Task<T> _ExecuteAsync<T>(Func<SftpClient, CancellationToken, Task<T>> operation, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(operation);

        await _Gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return await operation(_GetClient(), cancellationToken).ConfigureAwait(false);
        }
        finally { _Gate.Release(); }
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // [interface] IAdapter                                                                                             //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <inheritdoc />
    public IDirectory OpenDirectory(string path = ".")
    {
        string remotePath = _NormalizePath(_WorkingDirectory, path);
        _SftpElementInfo? info = _GetInfo(remotePath);

        if(info is null || !info.Value.IsDirectory) { throw new DirectoryNotFoundException($"SFTP directory '{remotePath}' was not found."); }

        return new SftpDirectory(this, info.Value);
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // [interface] IDisposable                                                                                          //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <inheritdoc />
    public void Dispose()
    {
        DisposeAsync().AsTask().GetAwaiter().GetResult();
    }


    /// <summary>Rejects new client operations and waits for the active client operation before closing.</summary>
    /// <returns>A task representing completion of resource disposal.</returns>
    public ValueTask DisposeAsync()
    {
        return new ValueTask(_Lifetime.CloseAsync(_Gate, () =>
        {
            SftpClient? client = _Client;
            _Client = null;
            client?.Dispose();
        }));
    }
}
