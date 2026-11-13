using Robbiblubber.Util.FileStorageAdapters.Internal;

namespace Robbiblubber.Util.FileStorageAdapters.Ftp;

using System.Net;
using System.Text;

using FluentFTP;
using FluentFTP.Exceptions;



/// <summary>This class provides an adapter for FTP file systems.</summary>
public sealed class FtpAdapter: IAdapter, IDisposable, IAsyncDisposable
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // private members                                                                                                  //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>The FTP client used to communicate with the FTP server.</summary>
    private FtpClient? _Client;

    /// <summary>Serializes access to the FTP control connection.</summary>
    private readonly SemaphoreSlim _Gate = new(1, 1);

    /// <summary>Coordinates closing with active client access.</summary>
    private readonly _AdapterLifetime _Lifetime = new();



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // internal properties                                                                                              //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Gets the working directory captured when the FTP connection was opened.</summary>
    internal string _WorkingDirectory
    {
        get; private set;
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // constructors                                                                                                     //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Creates a new instance of this class.</summary>
    /// <param name="client">The FTP client used to communicate with the FTP server.</param>
    public FtpAdapter(FtpClient client)
    {
        ArgumentNullException.ThrowIfNull(client);

        _Client = client;
        if(!_Client.IsConnected) { _Client.Connect(); }

        string workingDirectory = _Client.GetWorkingDirectory();
        _WorkingDirectory = string.IsNullOrWhiteSpace(workingDirectory) ? "/" : _NormalizePath("/", workingDirectory);
    }


    /// <summary>Creates a new instance of this class.</summary>
    /// <param name="host">The host name or IP address of the FTP server.</param>
    /// <param name="port">The port number to use for the FTP connection.</param>
    /// <param name="username">The username to use for authentication.</param>
    /// <param name="password">The password to use for authentication.</param>
    public FtpAdapter(string host, int port, string? username = null, string? password = null): this(_CreateClient(host, port, username, password, null))
    {}


    /// <summary>Creates a new instance of this class.</summary>
    /// <param name="host">The host name or IP address of the FTP server.</param>
    /// <param name="port">The port number to use for the FTP connection.</param>
    /// <param name="username">The username to use for authentication.</param>
    /// <param name="password">The password to use for authentication.</param>
    /// <param name="options">The FTP connection options.</param>
    public FtpAdapter(string host, int port, string? username, string? password, FtpAdapterOptions options): this(_CreateClient(host, port, username, password, options))
    {}


    /// <summary>Creates a new instance of this class.</summary>
    /// <param name="host">The host name or IP address of the FTP server.</param>
    /// <param name="username">The username to use for authentication.</param>
    /// <param name="password">The password to use for authentication.</param>
    public FtpAdapter(string host, string? username = null, string? password = null): this(host, -1, username, password)
    {}


    /// <summary>Creates a new instance of this class.</summary>
    /// <param name="host">The host name or IP address of the FTP server.</param>
    /// <param name="username">The username to use for authentication.</param>
    /// <param name="password">The password to use for authentication.</param>
    /// <param name="options">The FTP connection options.</param>
    public FtpAdapter(string host, string? username, string? password, FtpAdapterOptions options): this(host, -1, username, password, options)
    {}


    /// <summary>Creates a new instance of this class.</summary>
    /// <param name="host">The host name or IP address of the FTP server.</param>
    /// <param name="options">The FTP connection options.</param>
    public FtpAdapter(string host, FtpAdapterOptions options): this(host, -1, null, null, options)
    {}


    /// <summary>Creates a new instance of this class.</summary>
    /// <param name="host">The host name or IP address of the FTP server.</param>
    /// <param name="port">The port number to use for the FTP connection.</param>
    /// <param name="options">The FTP connection options.</param>
    public FtpAdapter(string host, int port, FtpAdapterOptions options): this(host, port, null, null, options)
    {}


    /// <summary>Creates a new instance of this class.</summary>
    /// <param name="host">The host name or IP address of the FTP server.</param>
    /// <param name="port">The port number to use for the FTP connection.</param>
    /// <param name="credentials">The credentials to use for authentication.</param>
    public FtpAdapter(string host, int port, NetworkCredential credentials): this(_CreateClient(host, port, credentials, null))
    {}


    /// <summary>Creates a new instance of this class.</summary>
    /// <param name="host">The host name or IP address of the FTP server.</param>
    /// <param name="port">The port number to use for the FTP connection.</param>
    /// <param name="credentials">The credentials to use for authentication.</param>
    /// <param name="options">The FTP connection options.</param>
    public FtpAdapter(string host, int port, NetworkCredential credentials, FtpAdapterOptions options): this(_CreateClient(host, port, credentials, options))
    {}


    /// <summary>Creates a new instance of this class.</summary>
    /// <param name="host">The host name or IP address of the FTP server.</param>
    /// <param name="credentials">The credentials to use for authentication.</param>
    public FtpAdapter(string host, NetworkCredential credentials): this(host, -1, credentials)
    {}


    /// <summary>Creates a new instance of this class.</summary>
    /// <param name="host">The host name or IP address of the FTP server.</param>
    /// <param name="credentials">The credentials to use for authentication.</param>
    /// <param name="options">The FTP connection options.</param>
    public FtpAdapter(string host, NetworkCredential credentials, FtpAdapterOptions options): this(host, -1, credentials, options)
    {}



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // public static methods                                                                                            //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Opens an FTP directory using the specified client.</summary>
    /// <param name="client">The FTP client used to communicate with the FTP server.</param>
    /// <param name="path">The path to the directory.</param>
    /// <returns>The opened directory.</returns>
    public static IDirectory Open(FtpClient client, string path = ".")
    {
        return new FtpAdapter(client).OpenDirectory(path);
    }


    /// <summary>Opens an FTP directory.</summary>
    /// <param name="host">The hostname or IP address of the server.</param>
    /// <param name="port">The server port.</param>
    /// <param name="username">The username for authentication.</param>
    /// <param name="password">The password for authentication.</param>
    /// <param name="path">The absolute or relative path.</param>
    /// <returns>The opened directory.</returns>
    public static IDirectory Open(string host, int port, string username, string password, string path = ".")
    {
        return new FtpAdapter(host, port, username, password).OpenDirectory(path);
    }


    /// <summary>Opens an FTP directory.</summary>
    /// <param name="host">The hostname or IP address of the server.</param>
    /// <param name="username">The username for authentication.</param>
    /// <param name="password">The password for authentication.</param>
    /// <param name="path">The absolute or relative path.</param>
    /// <returns>The opened directory.</returns>
    public static IDirectory Open(string host, string? username = null, string? password = null, string path = ".")
    {
        return new FtpAdapter(host, username, password).OpenDirectory(path);
    }


    /// <summary>Opens an FTP directory.</summary>
    /// <param name="host">The hostname or IP address of the server.</param>
    /// <param name="port">The server port.</param>
    /// <param name="path">The absolute or relative path.</param>
    /// <returns>The opened directory.</returns>
    public static IDirectory Open(string host, int port, string path = ".")
    {
        return new FtpAdapter(host, port).OpenDirectory(path);
    }


    /// <summary>Opens an FTP directory.</summary>
    /// <param name="host">The hostname or IP address of the server.</param>
    /// <param name="path">The absolute or relative path.</param>
    /// <returns>The opened directory.</returns>
    public static IDirectory Open(string host, string path = ".")
    {
        return new FtpAdapter(host).OpenDirectory(path);
    }


    /// <summary>Opens an FTP directory.</summary>
    /// <param name="host">The hostname or IP address of the server.</param>
    /// <param name="port">The server port.</param>
    /// <param name="credentials">The credentials used for authentication.</param>
    /// <param name="path">The absolute or relative path.</param>
    /// <returns>The opened directory.</returns>
    public static IDirectory Open(string host, int port, NetworkCredential credentials, string path = ".")
    {
        return new FtpAdapter(host, port, credentials).OpenDirectory(path);
    }


    /// <summary>Opens an FTP directory.</summary>
    /// <param name="host">The hostname or IP address of the server.</param>
    /// <param name="credentials">The credentials used for authentication.</param>
    /// <param name="path">The absolute or relative path.</param>
    /// <returns>The opened directory.</returns>
    public static IDirectory Open(string host, NetworkCredential credentials, string path = ".")
    {
        return new FtpAdapter(host, credentials).OpenDirectory(path);
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // internal static methods                                                                                          //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Resolves a provider-independent path relative to the specified FTP directory.</summary>
    /// <param name="basePath">The base path used to resolve relative paths.</param>
    /// <param name="path">The absolute or relative path.</param>
    /// <returns>The normalized absolute path.</returns>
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


    /// <summary>Gets the parent path of an absolute FTP path.</summary>
    /// <param name="path">The absolute or relative path.</param>
    /// <returns>The parent path.</returns>
    internal static string _GetParentPath(string path)
    {
        string normalized = _NormalizePath("/", path);
        if(normalized == "/") { return "/"; }

        int separator = normalized.LastIndexOf('/');
        return separator <= 0 ? "/" : normalized[..separator];
    }


    /// <summary>Gets the final name of an absolute FTP path.</summary>
    /// <param name="path">The absolute or relative path.</param>
    /// <returns>The final path segment.</returns>
    internal static string _GetName(string path)
    {
        string normalized = _NormalizePath("/", path);
        if(normalized == "/") { return "/"; }

        return normalized[(normalized.LastIndexOf('/') + 1)..];
    }


    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // internal methods                                                                                                 //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Resolves an element destination without traversing the FTP hierarchy from the server root.</summary>
    /// <param name="element">The element used as the starting point for path resolution.</param>
    /// <param name="path">The absolute or relative path.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>A task containing the destination directory and element name.</returns>
    internal async Task<(IDirectory Directory, string Name)> _ResolvePathAsync(IElement element, string path, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(element);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        string normalizedInput = path.Replace('\\', '/');
        string pathWithoutTrailingSeparators = normalizedInput.TrimEnd('/');
        if(pathWithoutTrailingSeparators.Length == 0)
        {
            throw new ArgumentException("The path does not contain an element name.", nameof(path));
        }

        string finalSegment = pathWithoutTrailingSeparators[(pathWithoutTrailingSeparators.LastIndexOf('/') + 1)..];
        if(finalSegment is "." or "..")
        {
            throw new ArgumentException("The path must end with an element name.", nameof(path));
        }

        string basePath = element is IDirectory ? element.Path : _GetParentPath(element.Path);
        string destinationPath = _NormalizePath(basePath, normalizedInput);
        string parentPath = _GetParentPath(destinationPath);
        string name = _GetName(destinationPath);

        _FtpElementInfo? parentInfo = await _GetInfoAsync(parentPath, cancellationToken).ConfigureAwait(false);
        if(parentInfo is null || !parentInfo.Value.IsDirectory)
        {
            throw new DirectoryNotFoundException($"FTP directory '{parentPath}' was not found.");
        }

        return (new FtpDirectory(this, parentInfo.Value), name);
    }


    /// <summary>Executes an FTP operation while holding exclusive access to the client.</summary>
    /// <param name="operation">The operation to execute while holding the client gate.</param>
    /// <typeparam name="T">The type of operation result.</typeparam>
    /// <returns>The result of the operation.</returns>
    internal T _Execute<T>(Func<FtpClient, T> operation)
    {
        ArgumentNullException.ThrowIfNull(operation);

        _Gate.Wait();
        try
        {
            return operation(_GetClient());
        }
        finally { _Gate.Release(); }
    }


    /// <summary>Executes an FTP operation asynchronously while holding exclusive access to the client.</summary>
    /// <param name="operation">The operation to execute while holding the client gate.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <typeparam name="T">The type of operation result.</typeparam>
    /// <returns>A task containing the result of the operation.</returns>
    internal async Task<T> _ExecuteAsync<T>(Func<FtpClient, T> operation, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(operation);

        await _Gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            FtpClient client = _GetClient();
            return await Task.Run(() => operation(client), CancellationToken.None).ConfigureAwait(false);
        }
        finally { _Gate.Release(); }
    }


    /// <summary>Executes an asynchronous stream operation while holding exclusive access to the client.</summary>
    /// <param name="operation">The operation to execute while holding the client gate.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <typeparam name="T">The type of operation result.</typeparam>
    /// <returns>A task containing the result of the stream operation.</returns>
    internal async Task<T> _ExecuteStreamAsync<T>(Func<FtpClient, CancellationToken, Task<T>> operation, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(operation);

        await _Gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return await operation(_GetClient(), cancellationToken).ConfigureAwait(false);
        }
        finally { _Gate.Release(); }
    }


    /// <summary>Downloads a file and returns a local read-only snapshot without retaining the client gate.</summary>
    /// <param name="path">The absolute or relative path.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>A task containing a completed, read-only download snapshot.</returns>
    internal async Task<Stream> _OpenReadAsync(string path, CancellationToken cancellationToken)
    {
        await _Gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            FtpClient client = _GetClient();
            return await _BufferedReadStream.CreateAsync(
                async token => await Task.Run(() => client.OpenRead(path), CancellationToken.None).ConfigureAwait(false),
                cancellationToken).ConfigureAwait(false);
        }
        finally { _Gate.Release(); }
    }


    /// <summary>Gets metadata for the specified FTP element.</summary>
    /// <param name="path">The absolute or relative path.</param>
    /// <returns>The element metadata, or null when the element does not exist.</returns>
    internal _FtpElementInfo? _GetInfo(string path)
    {
        string normalized = _NormalizePath("/", path);
        return _Execute(client => _GetInfoCore(client, normalized));
    }


    /// <summary>Gets metadata for the specified FTP element asynchronously.</summary>
    /// <param name="path">The absolute or relative path.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>A task containing the element metadata, or null when the element does not exist.</returns>
    internal Task<_FtpElementInfo?> _GetInfoAsync(string path, CancellationToken cancellationToken)
    {
        string normalized = _NormalizePath("/", path);
        return _ExecuteAsync(client => _GetInfoCore(client, normalized), cancellationToken);
    }


    /// <summary>Gets the direct children of an FTP directory asynchronously.</summary>
    /// <param name="path">The absolute or relative path.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>A task containing the directory listing.</returns>
    internal Task<IReadOnlyList<_FtpElementInfo>> _GetListingAsync(string path, CancellationToken cancellationToken)
    {
        string normalized = _NormalizePath("/", path);

        return _ExecuteAsync<IReadOnlyList<_FtpElementInfo>>(client =>
        {
            List<_FtpElementInfo> result = new();
            foreach(FtpListItem i in client.GetListing(normalized))
            {
                if(i.Name is "." or "..") { continue; }

                string itemPath = _NormalizePath(normalized, i.Name);
                _FtpElementInfo? item = _FromListItem(client, itemPath, i);
                if(item is _FtpElementInfo element) { result.Add(element); }
            }

            return result;
        }, cancellationToken);
    }


    /// <summary>Calculates the aggregate size of an FTP directory.</summary>
    /// <param name="path">The absolute or relative path.</param>
    /// <param name="isLink">Whether the directory is a symbolic link.</param>
    /// <returns>The total file size in bytes, or zero for a symbolic link.</returns>
    internal long _GetDirectorySize(string path, bool isLink)
    {
        if(isLink) { return 0; }

        string normalized = _NormalizePath("/", path);
        return _Execute(client =>
        {
            long size = 0;
            Stack<string> pending = new();
            HashSet<string> visited = new(StringComparer.Ordinal);
            pending.Push(normalized);

            while(pending.Count > 0)
            {
                string current = pending.Pop();
                if(!visited.Add(current)) { continue; }

                foreach(FtpListItem i in client.GetListing(current))
                {
                    if(i.Name is "." or "..") { continue; }

                    string itemPath = _NormalizePath(current, i.Name);
                    if(i.Type == FtpObjectType.File)
                    {
                        size = checked(size + Math.Max(0, i.Size));
                    }
                    else if(i.Type == FtpObjectType.Directory)
                    {
                        pending.Push(itemPath);
                    }
                }
            }

            return size;
        });
    }


    /// <summary>Creates an element instance from FTP metadata.</summary>
    /// <param name="info">The element metadata.</param>
    /// <returns>The element represented by the metadata.</returns>
    internal IElement _CreateElement(_FtpElementInfo info)
    {
        return info.IsDirectory ? new FtpDirectory(this, info) : new FtpFile(this, info);
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // private static methods                                                                                           //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Creates an FTP client from individual credentials.</summary>
    /// <param name="host">The hostname or IP address of the server.</param>
    /// <param name="port">The server port.</param>
    /// <param name="username">The username for authentication.</param>
    /// <param name="password">The password for authentication.</param>
    /// <param name="options">The connection and transfer options.</param>
    /// <returns>The configured FTP client.</returns>
    private static FtpClient _CreateClient(string host, int port, string? username, string? password, FtpAdapterOptions? options)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(host);

        int effectivePort = port < 1 && options?.Security == FtpSecurity.IMPLICIT_TLS ? 990 : port;
        FtpClient client;

        if(username is null)
        {
            client = effectivePort < 1 ? new FtpClient(host) : new FtpClient(host, effectivePort);
        }
        else { client = effectivePort < 1 ? new FtpClient(host, username, password) : new FtpClient(host, username, password, effectivePort); }

        _ApplyOptions(client, options);
        return client;
    }


    /// <summary>Creates an FTP client from a credential object.</summary>
    /// <param name="host">The hostname or IP address of the server.</param>
    /// <param name="port">The server port.</param>
    /// <param name="credentials">The credentials used for authentication.</param>
    /// <param name="options">The connection and transfer options.</param>
    /// <returns>The configured FTP client.</returns>
    private static FtpClient _CreateClient(string host, int port, NetworkCredential credentials, FtpAdapterOptions? options)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(host);
        ArgumentNullException.ThrowIfNull(credentials);

        int effectivePort = port < 1 && options?.Security == FtpSecurity.IMPLICIT_TLS ? 990 : port;
        FtpClient client = effectivePort < 1 ? new FtpClient(host, credentials) : new FtpClient(host, credentials, effectivePort);

        _ApplyOptions(client, options);
        return client;
    }


    /// <summary>Applies adapter connection options before the FTP client is connected.</summary>
    /// <param name="client">The FTP client used for the operation.</param>
    /// <param name="options">The connection and transfer options.</param>
    private static void _ApplyOptions(FtpClient client, FtpAdapterOptions? options)
    {
        ArgumentNullException.ThrowIfNull(client);
        if(options is null) { return; }

        client.Config.EncryptionMode = options.Security switch
        {
            FtpSecurity.NONE => FtpEncryptionMode.None,
            FtpSecurity.EXPLICIT_TLS => FtpEncryptionMode.Explicit,
            FtpSecurity.IMPLICIT_TLS => FtpEncryptionMode.Implicit,
            _ => throw new ArgumentOutOfRangeException(nameof(options), options.Security, "Unsupported FTP security mode.")
        };

        client.Config.DataConnectionEncryption = options.Security != FtpSecurity.NONE;
        client.Config.DataConnectionType = options.DataConnectionMode switch
        {
            FtpDataConnectionMode.PASSIVE => FtpDataConnectionType.AutoPassive,
            FtpDataConnectionMode.ACTIVE => FtpDataConnectionType.AutoActive,
            _ => throw new ArgumentOutOfRangeException(nameof(options), options.DataConnectionMode, "Unsupported FTP data connection mode.")
        };

        client.Config.InternetProtocolVersions = options.InternetProtocol switch
        {
            FtpInternetProtocol.ANY => FtpIpVersion.ANY,
            FtpInternetProtocol.IPV4 => FtpIpVersion.IPv4,
            FtpInternetProtocol.IPV6 => FtpIpVersion.IPv6,
            _ => throw new ArgumentOutOfRangeException(nameof(options), options.InternetProtocol, "Unsupported FTP internet protocol.")
        };

        client.Config.SocketKeepAlive = options.SocketKeepAlive;
        client.Config.ValidateAnyCertificate = options.AcceptAnyCertificate;
        client.Config.ValidateCertificateRevocation = options.ValidateCertificateRevocation;

        if(options.Security == FtpSecurity.NONE && (options.AcceptAnyCertificate || options.ValidateCertificateRevocation))
        {
            throw new ArgumentException("Certificate options require an FTPS security mode.", nameof(options));
        }
        if(options.AcceptAnyCertificate && options.ValidateCertificateRevocation)
        {
            throw new ArgumentException("Accepting any certificate cannot be combined with certificate revocation validation.", nameof(options));
        }

        if(options.ConnectTimeout is TimeSpan connectTimeout)
        {
            client.Config.ConnectTimeout = _GetTimeoutMilliseconds(connectTimeout, nameof(options.ConnectTimeout));
        }
        if(options.ReadTimeout is TimeSpan readTimeout)
        {
            client.Config.ReadTimeout = _GetTimeoutMilliseconds(readTimeout, nameof(options.ReadTimeout));
        }
        if(options.WriteTimeout is TimeSpan writeTimeout)
        {
            client.Config.WriteTimeout = _GetTimeoutMilliseconds(writeTimeout, nameof(options.WriteTimeout));
        }
        if(options.DataConnectionConnectTimeout is TimeSpan dataConnectTimeout)
        {
            client.Config.DataConnectionConnectTimeout = _GetTimeoutMilliseconds(dataConnectTimeout, nameof(options.DataConnectionConnectTimeout));
        }
        if(options.DataConnectionReadTimeout is TimeSpan dataReadTimeout)
        {
            client.Config.DataConnectionReadTimeout = _GetTimeoutMilliseconds(dataReadTimeout, nameof(options.DataConnectionReadTimeout));
        }
        if(options.DataConnectionWriteTimeout is TimeSpan dataWriteTimeout)
        {
            client.Config.DataConnectionWriteTimeout = _GetTimeoutMilliseconds(dataWriteTimeout, nameof(options.DataConnectionWriteTimeout));
        }

        if(options.EncodingName is not null)
        {
            if(string.IsNullOrWhiteSpace(options.EncodingName)) { throw new ArgumentException("The FTP encoding name must not be empty.", nameof(options)); }

            client.Encoding = Encoding.GetEncoding(options.EncodingName.Trim());
        }
    }


    /// <summary>Converts a positive timeout to the millisecond representation expected by FluentFTP.</summary>
    /// <param name="timeout">The timeout to convert.</param>
    /// <param name="parameterName">The parameter name reported for an invalid timeout.</param>
    /// <returns>The timeout in milliseconds.</returns>
    private static int _GetTimeoutMilliseconds(TimeSpan timeout, string parameterName)
    {
        double milliseconds = timeout.TotalMilliseconds;
        if(double.IsNaN(milliseconds) || double.IsInfinity(milliseconds) || milliseconds <= 0 || milliseconds > int.MaxValue)
        {
            throw new ArgumentOutOfRangeException(parameterName, timeout, "The timeout must be greater than zero and no greater than Int32.MaxValue milliseconds.");
        }

        return checked((int) Math.Ceiling(milliseconds));
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // private methods                                                                                                  //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Gets the current FTP client or throws if the adapter has been disposed.</summary>
    /// <returns>The active FTP client.</returns>
    private FtpClient _GetClient()
    {
        _Lifetime.ThrowIfClosing(this);
        ObjectDisposedException.ThrowIf(_Client is null, this);
        if(!_Client.IsConnected) { _Client.Connect(); }
        return _Client;
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // private static methods                                                                                           //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Gets metadata for an FTP element. The caller must hold the client gate.</summary>
    /// <param name="client">The FTP client used for the operation.</param>
    /// <param name="path">The absolute or relative path.</param>
    /// <returns>The element metadata, or null when the element does not exist.</returns>
    private static _FtpElementInfo? _GetInfoCore(FtpClient client, string path)
    {
        if(path == "/") { return _FtpElementInfo.Root; }

        string parent = _GetParentPath(path);
        string name = _GetName(path);

        try
        {
            foreach(FtpListItem i in client.GetListing(parent))
            {
                if(string.Equals(i.Name, name, StringComparison.Ordinal)) { return _FromListItem(client, path, i); }
            }
        }
        catch(FtpCommandException) {}

        if(client.DirectoryExists(path))
        {
            return new _FtpElementInfo(name, path, true, false, 0, null, null);
        }

        if(client.FileExists(path))
        {
            long size = 0;
            try
            {
                size = Math.Max(0, client.GetFileSize(path));
            }
            catch(FtpCommandException) {}

            return new _FtpElementInfo(name, path, false, false, size, null, null);
        }

        return null;
    }


    /// <summary>Converts FluentFTP listing metadata. The caller must hold the client gate.</summary>
    /// <param name="client">The FTP client used for the operation.</param>
    /// <param name="path">The absolute or relative path.</param>
    /// <param name="item">The FTP listing entry.</param>
    /// <returns>The converted element metadata, or null when the listing entry cannot be represented.</returns>
    private static _FtpElementInfo? _FromListItem(FtpClient client, string path, FtpListItem item)
    {
        bool isDirectory;
        bool isLink = (item.Type == FtpObjectType.Link);

        if(item.Type == FtpObjectType.Directory)
        {
            isDirectory = true;
        }
        else if(item.Type == FtpObjectType.File)
        {
            isDirectory = false;
        }
        else if(isLink && client.DirectoryExists(path))
        {
            isDirectory = true;
        }
        else if(isLink && client.FileExists(path))
        {
            isDirectory = false;
        }
        else
        {
            return null;
        }

        return new _FtpElementInfo(item.Name, path, isDirectory, isLink, isDirectory ? 0 : Math.Max(0, item.Size), _ConvertDate(item.Created), _ConvertDate(item.Modified));
    }


    /// <summary>Converts a FluentFTP timestamp to an optional timestamp.</summary>
    /// <param name="value">The timestamp returned by the FTP server.</param>
    /// <returns>The timestamp, or null when no timestamp is available.</returns>
    private static DateTimeOffset? _ConvertDate(DateTime value)
    {
        if(value == DateTime.MinValue) { return null; }

        return new DateTimeOffset(value);
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // [interface] IAdapter                                                                                             //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <inheritdoc />
    public IDirectory OpenDirectory(string path = ".")
    {
        string remotePath = _NormalizePath(_WorkingDirectory, path);
        _FtpElementInfo? info = _GetInfo(remotePath);

        if(info is null || !info.Value.IsDirectory) { throw new DirectoryNotFoundException($"FTP directory '{remotePath}' was not found."); }

        return new FtpDirectory(this, info.Value);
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
            FtpClient? client = _Client;
            _Client = null;
            client?.Dispose();
        }));
    }
}
