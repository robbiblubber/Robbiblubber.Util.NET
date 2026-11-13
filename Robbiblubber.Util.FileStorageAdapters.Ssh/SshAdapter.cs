using Robbiblubber.Util.FileStorageAdapters.Internal;

namespace Robbiblubber.Util.FileStorageAdapters.Ssh;

using System.Globalization;
using System.Text;

using Renci.SshNet;



/// <summary>This class provides a file-system adapter implemented through commands executed over SSH.</summary>
/// <remarks>The remote host must provide a POSIX shell together with GNU <c>find</c> and GNU <c>stat</c>.</remarks>
public sealed class SshAdapter: IAdapter, IDisposable, IAsyncDisposable
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // private members                                                                                                  //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>The underlying SSH client.</summary>
    private SshClient? _Client;

    /// <summary>A semaphore used to gate access to the SSH client.</summary>
    private readonly SemaphoreSlim _Gate = new(1, 1);

    /// <summary>Coordinates closing with active client access.</summary>
    private readonly _AdapterLifetime _Lifetime = new();



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // constructors                                                                                                     //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////


    /// <summary>Creates a new instance of this class.</summary>
    /// <param name="host">The hostname or IP address of the SSH server.</param>
    /// <param name="username">The username for authentication.</param>
    /// <param name="password">The password for authentication.</param>
    public SshAdapter(string host, string username, string password): this(host, 22, username, password, null)
    {}


    /// <summary>Creates a new instance of this class.</summary>
    /// <param name="host">The hostname or IP address of the SSH server.</param>
    /// <param name="port">The port number of the SSH server.</param>
    /// <param name="username">The username for authentication.</param>
    /// <param name="password">The password for authentication.</param>
    public SshAdapter(string host, int port, string username, string password): this(host, port, username, password, null)
    {}


    /// <summary>Creates a new instance of this class.</summary>
    /// <param name="host">The hostname or IP address of the SSH server.</param>
    /// <param name="username">The username for authentication.</param>
    /// <param name="password">The password for authentication.</param>
    /// <param name="options">The SSH adapter options.</param>
    public SshAdapter(string host, string username, string? password, SshAdapterOptions options): this(host, 22, username, password, options)
    {}


    /// <summary>Creates a new instance of this class.</summary>
    /// <param name="host">The hostname or IP address of the SSH server.</param>
    /// <param name="port">The port number of the SSH server.</param>
    /// <param name="username">The username for authentication.</param>
    /// <param name="password">The password for authentication.</param>
    /// <param name="options">The SSH adapter options.</param>
    public SshAdapter(string host, int port, string username, string? password, SshAdapterOptions? options)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(host);
        ArgumentException.ThrowIfNullOrWhiteSpace(username);
        if(port is < 1 or > 65535) { throw new ArgumentOutOfRangeException(nameof(port)); }

        options ??= new SshAdapterOptions();
        _ValidateTimeout(options.ConnectTimeout, nameof(options.ConnectTimeout));
        _ValidateTimeout(options.OperationTimeout, nameof(options.OperationTimeout));
        _ValidateTimeout(options.KeepAliveInterval, nameof(options.KeepAliveInterval));

        _Encoding = options.Encoding ?? throw new ArgumentNullException(nameof(options.Encoding));
        _Password = password;
        _PrivateKeyPath = options.PrivateKeyPath;
        _PrivateKeyPassphrase = options.PrivateKeyPassphrase;
        _HostKeyFingerprint = options.HostKeyFingerprint;
        _ConnectTimeout = options.ConnectTimeout;
        _OperationTimeout = options.OperationTimeout;
        _KeepAliveInterval = options.KeepAliveInterval;

        List<AuthenticationMethod> authentication = new();
        if(password is not null) { authentication.Add(new PasswordAuthenticationMethod(username, password)); }

        if(options.PrivateKeyPath is not null)
        {
            if(string.IsNullOrWhiteSpace(options.PrivateKeyPath))
            {
                throw new ArgumentException("The private-key path must not be empty.", nameof(options));
            }

            PrivateKeyFile key = options.PrivateKeyPassphrase is null ? new PrivateKeyFile(options.PrivateKeyPath) : new PrivateKeyFile(options.PrivateKeyPath, options.PrivateKeyPassphrase);
            authentication.Add(new PrivateKeyAuthenticationMethod(username, key));
        }

        if(authentication.Count == 0) { throw new ArgumentException("Password or private-key authentication must be configured.", nameof(password)); }

        ConnectionInfo connectionInfo = new(host, port, username, authentication.ToArray()) { Encoding = _Encoding };
        _Host = connectionInfo.Host;
        _Port = connectionInfo.Port;
        _UserName = connectionInfo.Username;
        if(options.ConnectTimeout is TimeSpan connectTimeout) { connectionInfo.Timeout = connectTimeout; }

        SshClient client = new(connectionInfo);
        if(options.KeepAliveInterval is TimeSpan keepAliveInterval) { client.KeepAliveInterval = keepAliveInterval; }

        string? expectedFingerprint = _NormalizeFingerprint(options.HostKeyFingerprint);
        if(expectedFingerprint is not null)
        {
            client.HostKeyReceived += (_, e) => { e.CanTrust = string.Equals(expectedFingerprint, _NormalizeFingerprint(e.FingerPrintSHA256), StringComparison.Ordinal); };
        }

        try
        {
            client.ConnectAsync(CancellationToken.None).GetAwaiter().GetResult();
            _Client = client;

            using SshCommand command = client.CreateCommand(_SshPosixCommands.GetWorkingDirectory());
            _ApplyCommandTimeout(command);
            string workingDirectory = command.Execute().TrimEnd('\r', '\n');
            if(command.ExitStatus != 0 || string.IsNullOrWhiteSpace(workingDirectory)) { throw new IOException($"The initial SSH working directory could not be determined: {command.Error.Trim()}"); }

            _WorkingDirectory = _NormalizePath("/", workingDirectory);
        }
        catch { client.Dispose(); throw; }
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // public static methods                                                                                            //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Opens an SSH-backed directory using password authentication.</summary>
    /// <param name="host">The SSH server host.</param>
    /// <param name="username">The SSH username.</param>
    /// <param name="password">The SSH password.</param>
    /// <param name="path">The initial directory path.</param>
    /// <returns>Returns an <see cref="IDirectory"/> representing the opened SSH-backed directory.</returns>
    public static IDirectory Open(string host, string username, string password, string path = ".")
    {
        return new SshAdapter(host, username, password).OpenDirectory(path);
    }


    /// <summary>Opens an SSH-backed directory using password authentication.</summary>
    /// <param name="host">The SSH server host.</param>
    /// <param name="port">The SSH server port.</param>
    /// <param name="username">The SSH username.</param>
    /// <param name="password">The SSH password.</param>
    /// <param name="path">The initial directory path.</param>
    /// <returns>Returns an <see cref="IDirectory"/> representing the opened SSH-backed directory.</returns>
    public static IDirectory Open(string host, int port, string username, string password, string path = ".")
    {
        return new SshAdapter(host, port, username, password).OpenDirectory(path);
    }


    /// <summary>Opens an SSH-backed directory using the specified connection options.</summary>
    /// <param name="host">The SSH server host.</param>
    /// <param name="port">The SSH server port.</param>
    /// <param name="username">The SSH username.</param>
    /// <param name="password">The SSH password.</param>
    /// <param name="options">The SSH adapter options.</param>
    /// <param name="path">The initial directory path.</param>
    /// <returns>Returns an <see cref="IDirectory"/> representing the opened SSH-backed directory.</returns>
    public static IDirectory Open(string host, int port, string username, string? password, SshAdapterOptions options, string path = ".")
    {
        return new SshAdapter(host, port, username, password, options).OpenDirectory(path);
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // internal properties                                                                                              //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Gets the underlying SSH client.</summary>
    internal string _Host
    {
        get;
    }


    /// <summary>Gets the underlying SSH client port.</summary>
    internal int _Port
    {
        get;
    }


    /// <summary>Gets the underlying SSH client username.</summary>
    internal string _UserName
    {
        get;
    }


    /// <summary>Gets the initial working directory on the remote host.</summary>
    internal string _WorkingDirectory
    {
        get; private set;
    }


    /// <summary>Gets the password used for password authentication, if any.</summary>
    internal string? _Password
    {
        get; private set;
    }


    /// <summary>Gets the path to the private key file used for private-key authentication, if any.</summary>
    internal string? _PrivateKeyPath
    {
        get; private set;
    }


    /// <summary>Gets the passphrase for the private key file used for private-key authentication, if any.</summary>
    internal string? _PrivateKeyPassphrase
    {
        get; private set;
    }


    /// <summary>Gets the expected host-key fingerprint, if any.</summary>
    internal string? _HostKeyFingerprint
    {
        get; private set;
    }


    /// <summary>Gets the connection timeout, if any.</summary>
    internal TimeSpan? _ConnectTimeout
    {
        get; private set;
    }


    /// <summary>Gets the operation timeout, if any.</summary>
    internal TimeSpan? _OperationTimeout
    {
        get; private set;
    }


    /// <summary>Gets the keep-alive interval, if any.</summary>
    internal TimeSpan? _KeepAliveInterval
    {
        get; private set;
    }


    /// <summary>Gets the encoding used for text-based operations.</summary>
    internal Encoding _Encoding
    {
        get; private set;
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // internal static methods                                                                                          //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Normalizes a remote path without restricting it to the initial directory.</summary>
    /// <param name="basePath">The base path.</param>
    /// <param name="path">The path to normalize.</param>
    /// <returns>Returns a normalized path.</returns>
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


    /// <summary>Gets the parent path of a remote path.</summary>
    /// <param name="path">The path to get the parent of.</param>
    /// <returns>Returns the parent path.</returns>
    internal static string _GetParentPath(string path)
    {
        string normalized = _NormalizePath("/", path);
        if(normalized == "/") { return "/"; }

        int separator = normalized.LastIndexOf('/');

        return separator <= 0 ? "/" : normalized[..separator];
    }


    /// <summary>Gets the name of a remote path.</summary>
    /// <param name="path">The path to get the name of.</param>
    /// <returns>Returns the name of the path.</returns>
    internal static string _GetName(string path)
    {
        string normalized = _NormalizePath("/", path);
        if(normalized == "/") { return "/"; }

        return normalized[(normalized.LastIndexOf('/') + 1)..];
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // private static methods                                                                                           //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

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


    /// <summary>Normalizes a host-key fingerprint.</summary>
    /// <param name="value">The host-key fingerprint to normalize.</param>
    /// <returns>Returns the normalized host-key fingerprint.</returns>
    private static string? _NormalizeFingerprint(string? value)
    {
        if(value is null) { return null; }
        string normalized = value.Trim();

        if(normalized.Length == 0) { throw new ArgumentException("The host-key fingerprint must not be empty.", nameof(value)); }

        return normalized.StartsWith("SHA256:", StringComparison.OrdinalIgnoreCase) ? normalized[7..] : normalized;
    }


    /// <summary>Parses a Unix time value.</summary>
    /// <param name="value">The Unix time value to parse.</param>
    /// <returns>Returns the parsed DateTimeOffset value, or null if the value is invalid.</returns>
    private static DateTimeOffset? _ParseUnixTime(string value)
    {
        if(!long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out long seconds) || seconds <= 0) { return null; }

        try
        {
            return DateTimeOffset.FromUnixTimeSeconds(seconds);
        }
        catch(ArgumentOutOfRangeException) { return null; }
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // internal static methods                                                                                          //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Ensures that a command result indicates success.</summary>
    /// <param name="result">The command result to check.</param>
    /// <param name="operation">The operation being performed.</param>
    internal static void _EnsureSuccess(_SshCommandResult result, string operation)
    {
        if(result.ExitStatus == 0) { return; }

        string detail = result.Error.Trim();
        throw new IOException(detail.Length == 0 ? $"Could not {operation}; the remote command exited with status {result.ExitStatus}." : $"Could not {operation}: {detail}");
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // internal methods                                                                                                 //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Resolves a path relative to a given element.</summary>
    /// <param name="element">The element to resolve the path relative to.</param>
    /// <param name="path">The path to resolve.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>Returns a tuple containing the directory and the name of the resolved path.</returns>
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
        _SshElementInfo? parentInfo = await _GetInfoAsync(parentPath, cancellationToken).ConfigureAwait(false);

        if(parentInfo is null || !parentInfo.Value.IsDirectory) { throw new DirectoryNotFoundException($"SSH directory '{parentPath}' was not found."); }

        return (new SshDirectory(this, parentInfo.Value), _GetName(destinationPath));
    }


    /// <summary>Gets the metadata for a remote path.</summary>
    /// <param name="path">The path to get the metadata for.</param>
    /// <returns>Returns the metadata for the path, or null if the path does not exist.</returns>
    internal _SshElementInfo? _GetInfo(string path)
    {
        return _GetInfoAsync(path, CancellationToken.None).GetAwaiter().GetResult();
    }


    /// <summary>Gets the metadata for a remote path.</summary>
    /// <param name="path">The path to get the metadata for.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>Returns the metadata for the path, or null if the path does not exist.</returns>
    internal async Task<_SshElementInfo?> _GetInfoAsync(string path, CancellationToken cancellationToken)
    {
        string normalized = _NormalizePath("/", path);
        _SshCommandResult result = await _ExecuteCommandAsync(_SshPosixCommands.GetInfo(normalized), cancellationToken).ConfigureAwait(false);

        if(result.ExitStatus == 44) { return null; }
        _EnsureSuccess(result, $"read metadata for '{normalized}'");

        string[] fields = result.Output.Split('\0');
        if(fields.Length < 6) { throw new IOException($"SSH metadata for '{normalized}' has an invalid format."); }

        bool isDirectory = fields[1] == "d";
        bool isLink = fields[0] == "l";
        if(!long.TryParse(fields[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out long size)) { throw new IOException($"SSH metadata for '{normalized}' contains an invalid size."); }

        return new _SshElementInfo(_GetName(normalized), normalized, isDirectory, isLink, isDirectory ? 0 : Math.Max(0, size), _ParseUnixTime(fields[3]), _ParseUnixTime(fields[4]));
    }


    /// <summary>Gets the listing of a remote directory.</summary>
    /// <param name="path">The path to get the listing for.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>Returns the listing of the directory.</returns>
    internal async Task<IReadOnlyList<_SshElementInfo>> _GetListingAsync(string path, CancellationToken cancellationToken)
    {
        string normalized = _NormalizePath("/", path);
        _SshCommandResult listing = await _ExecuteCommandAsync(_SshPosixCommands.GetListing(normalized), cancellationToken).ConfigureAwait(false);
        _EnsureSuccess(listing, $"list directory '{normalized}'");

        List<_SshElementInfo> result = new();
        foreach(string i in listing.Output.Split('\0', StringSplitOptions.RemoveEmptyEntries))
        {
            cancellationToken.ThrowIfCancellationRequested();
            _SshElementInfo? info = await _GetInfoAsync(i, cancellationToken).ConfigureAwait(false);
            if(info is _SshElementInfo element) { result.Add(element); }
        }

        return result;
    }


    /// <summary>Calculates the size of a remote directory.</summary>
    /// <param name="path">The path to calculate the size for.</param>
    /// <param name="isLink">Whether the path is a symbolic link.</param>
    /// <returns>Returns the size of the directory.</returns>
    internal long _GetDirectorySize(string path, bool isLink)
    {
        if(isLink) { return 0; }

        string normalized = _NormalizePath("/", path);
        _SshCommandResult result = _ExecuteCommandAsync(_SshPosixCommands.GetDirectorySize(normalized), CancellationToken.None).GetAwaiter().GetResult();
        _EnsureSuccess(result, $"calculate directory size for '{normalized}'");

        long size = 0;
        foreach(string i in result.Output.Split('\0', StringSplitOptions.RemoveEmptyEntries))
        {
            if(!long.TryParse(i, NumberStyles.Integer, CultureInfo.InvariantCulture, out long value)) { throw new IOException($"SSH directory size for '{normalized}' has an invalid format."); }

            size = checked(size + Math.Max(0, value));
        }
        return size;
    }


    /// <summary>Creates an <see cref="IElement"/> instance from the given metadata.</summary>
    /// <param name="info">The SSH element metadata.</param>
    /// <returns>Returns an <see cref="IElement"/> instance.</returns>
    internal IElement _CreateElement(_SshElementInfo info)
    {
        return info.IsDirectory ? new SshDirectory(this, info) : new SshFile(this, info);
    }


    /// <summary>Opens a remote file for reading.</summary>
    /// <param name="path">The path to the file to open.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>Returns a <see cref="Stream"/> for reading the file.</returns>
    internal async Task<Stream> _OpenReadAsync(string path, CancellationToken cancellationToken)
    {
        await _Gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            string normalized = _NormalizePath("/", path);
            using SshCommand command = _GetClient().CreateCommand(_SshPosixCommands.ReadFile(normalized));
            _ApplyCommandTimeout(command);
            return await _BufferedReadStream.CreateAsync(async (destination, token) =>
            {
                Task execution = command.ExecuteAsync(token);
                try
                {
                    await command.OutputStream.CopyToAsync(destination, token).ConfigureAwait(false);
                    await execution.ConfigureAwait(false);
                    _EnsureSuccess(new _SshCommandResult(string.Empty, command.Error, command.ExitStatus), $"read file '{normalized}'");
                }
                catch
                {
                    // Settle the command before the adapter gate is released, including failed local writes.
                    try { command.CancelAsync(); }
                    catch(Exception) { }
                    try { await execution.ConfigureAwait(false); }
                    catch(Exception) { }
                    throw;
                }
            }, cancellationToken).ConfigureAwait(false);
        }
        finally { _Gate.Release(); }
    }


    /// <summary>Writes a remote file from the given source stream.</summary>
    /// <param name="path">The path to the file to write.</param>
    /// <param name="source">The source stream to write from.</param>
    /// <param name="overwrite">Whether to overwrite the file if it exists.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>Returns a task representing the asynchronous operation.</returns>
    internal async Task _WriteFileAsync(string path, Stream source, bool overwrite, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(source);
        if(!source.CanRead) { throw new ArgumentException("The source stream is not readable.", nameof(source)); }
        if(!source.CanSeek)
        {
            await using Stream buffered = await _BufferedReadStream.CreateAsync(async (destination, token) => await source.CopyToAsync(destination, token).ConfigureAwait(false), cancellationToken).ConfigureAwait(false);
            await _WriteFileAsync(path, buffered, overwrite, cancellationToken).ConfigureAwait(false);
            return;
        }

        long length = source.Length - source.Position;
        if(length < 0) { throw new IOException("The source stream has an invalid position."); }
        string normalized = _NormalizePath("/", path);
        string commandText = _SshPosixCommands.WriteFile(normalized, overwrite, length);

        await _Gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            using SshCommand command = _GetClient().CreateCommand(commandText);
            _ApplyCommandTimeout(command);
            Task execution = command.ExecuteAsync(cancellationToken);

            try
            {
                await using(Stream input = command.CreateInputStream())
                {
                    await source.CopyToAsync(input, cancellationToken).ConfigureAwait(false);
                    await input.FlushAsync(cancellationToken).ConfigureAwait(false);
                }

                await execution.ConfigureAwait(false);
                _SshCommandResult result = new(command.Result, command.Error, command.ExitStatus);
                _EnsureSuccess(result, $"write file '{normalized}'");
            }
            catch
            {
                try { command.CancelAsync(); }
                catch(Exception) { }
                try { await execution.ConfigureAwait(false); }
                catch(Exception) { }
                throw;
            }
        }
        finally { _Gate.Release(); }
    }


    /// <summary>Executes a remote command over SSH.</summary>
    /// <param name="commandText">The command text to execute.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>Returns a task representing the asynchronous operation, with a <see cref="_SshCommandResult"/> as the result.</returns>
    internal Task<_SshCommandResult> _ExecuteCommandAsync(string commandText, CancellationToken cancellationToken)
    {
        return _ExecuteCommandCoreAsync(commandText, cancellationToken);
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // private methods                                                                                                  //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Gets the underlying SSH client, throwing an exception if the adapter has been disposed.</summary>
    /// <returns>Returns the underlying <see cref="SshClient"/>.</returns>
    private SshClient _GetClient()
    {
        _Lifetime.ThrowIfClosing(this);
        if(_Client is null) { throw new ObjectDisposedException(nameof(SshAdapter)); }
        return _Client;
    }


    /// <summary>Applies the operation timeout to the given SSH command.</summary>
    /// <param name="command">The SSH command to apply the timeout to.</param>
    private void _ApplyCommandTimeout(SshCommand command)
    {
        if(_OperationTimeout is TimeSpan timeout) { command.CommandTimeout = timeout; }
    }


    /// <summary>Executes a remote command over SSH.</summary>
    /// <param name="commandText">The command text to execute.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>Returns a task representing the asynchronous operation, with a <see cref="_SshCommandResult"/> as the result.</returns>
    private async Task<_SshCommandResult> _ExecuteCommandCoreAsync(string commandText, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(commandText);
        await _Gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            using SshCommand command = _GetClient().CreateCommand(commandText);
            _ApplyCommandTimeout(command);
            await command.ExecuteAsync(cancellationToken).ConfigureAwait(false);

            return new _SshCommandResult(command.Result, command.Error, command.ExitStatus);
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
        _SshElementInfo? info = _GetInfo(remotePath);

        if(info is null || !info.Value.IsDirectory) { throw new DirectoryNotFoundException($"SSH directory '{remotePath}' was not found."); }

        return new SshDirectory(this, info.Value);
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
            SshClient? client = _Client;
            _Client = null;
            client?.Dispose();
        }));
    }
}
