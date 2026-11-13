namespace Robbiblubber.Util.FileStorageAdapters.Ssh;

using System.Globalization;



/// <summary>This class creates initialized SFTP adapter attachments.</summary>
public sealed class SftpAttacher: IConfigurableAttacher
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // private static methods                                                                                           //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Parses an SFTP endpoint string into a host and port.</summary>
    /// <param name="value">The SFTP endpoint string.</param>
    /// <returns>A tuple containing the host and port.</returns>
    private static (string Host, int Port) _ParseEndpoint(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        string host;
        string? portValue = null;

        if(value[0] == '[')
        {
            int closingBracket = value.IndexOf(']');
            if(closingBracket < 0) { throw new ArgumentException($"Invalid SFTP endpoint '{value}'."); }

            host = value[1..closingBracket];
            string remainder = value[(closingBracket + 1)..];
            if(remainder.Length > 0)
            {
                if(remainder[0] != ':' || remainder.Length == 1) { throw new ArgumentException($"Invalid SFTP endpoint '{value}'."); }
                portValue = remainder[1..];
            }
        }
        else
        {
            int firstColon = value.IndexOf(':');
            int lastColon = value.LastIndexOf(':');
            if(firstColon >= 0 && firstColon == lastColon)
            {
                host = value[..firstColon];
                portValue = value[(firstColon + 1)..];
            }
            else { host = value; }
        }

        if(string.IsNullOrWhiteSpace(host)) { throw new ArgumentException($"Invalid SFTP endpoint '{value}'."); }

        if(portValue is null) { return (host, 22); }
        if(!int.TryParse(portValue, NumberStyles.None, CultureInfo.InvariantCulture, out int port) || port is < 1 or > 65535) { throw new ArgumentException($"'{portValue}' is not a valid SFTP port."); }

        return (host, port);
    }


    /// <summary>Gets the value of an option from the argument list.</summary>
    /// <param name="arguments">The list of arguments.</param>
    /// <param name="index">The current index in the argument list.</param>
    /// <returns>The value of the option.</returns>
    private static string _GetOptionValue(IReadOnlyList<string> arguments, ref int index)
    {
        if(++index >= arguments.Count) { throw new ArgumentException($"Option '{arguments[index - 1]}' requires a value."); }

        return arguments[index];
    }


    /// <summary>Parses a timeout value in seconds.</summary>
    /// <param name="value">The timeout value in seconds.</param>
    /// <returns>A <see cref="TimeSpan"/> representing the timeout.</returns>
    private static TimeSpan _ParseTimeout(string value)
    {
        if(!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int seconds) || seconds <= 0 || seconds > int.MaxValue / 1000)
        {
            throw new ArgumentException($"'{value}' is not a valid positive timeout in seconds.");
        }

        return TimeSpan.FromSeconds(seconds);
    }


    /// <summary>Parses a buffer size value in bytes.</summary>
    /// <param name="value">The buffer size value in bytes.</param>
    /// <returns>The buffer size as a <see cref="uint"/>.</returns>
    private static uint _ParseBufferSize(string value)
    {
        if(!uint.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out uint result) || result == 0) { throw new ArgumentException($"'{value}' is not a valid positive SFTP buffer size in bytes."); }

        return result;
    }


    /// <summary>Parses the command-line arguments for SFTP attachment.</summary>
    /// <param name="arguments">The list of command-line arguments.</param>
    /// <returns>An <see cref="_Options"/> instance representing the parsed options.</returns>
    private static _Options _ParseArguments(IReadOnlyList<string> arguments)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        if(arguments.Count == 0) { throw new ArgumentException("The SFTP host is required.", nameof(arguments)); }
        if(arguments[0].StartsWith("-", StringComparison.Ordinal)) { throw new ArgumentException("The SFTP host must be the first attachment argument.", nameof(arguments)); }

        (string host, int port) = _ParseEndpoint(arguments[0]);
        _Options options = new() { Host = host, Port = port };

        for(int i = 1; i < arguments.Count; i++)
        {
            switch(arguments[i])
            {
                case "--login":
                case "-a":
                    if(options.Login) { throw new ArgumentException("Option '--login' was specified more than once."); }
                    options.Login = true;
                    break;
                case "--user":
                    if(options.UserSpecified) { throw new ArgumentException("Option '--user' was specified more than once."); }
                    options.UserName = _GetOptionValue(arguments, ref i);
                    options.UserSpecified = true;
                    break;
                case "--passwd":
                case "--password":
                    if(options.PasswordSpecified) { throw new ArgumentException("The SFTP password was specified more than once."); }
                    options.Password = _GetOptionValue(arguments, ref i);
                    options.PasswordSpecified = true;
                    break;
                case "--key":
                    if(options.KeySpecified) { throw new ArgumentException("Option '--key' was specified more than once."); }
                    options.PrivateKeyPath = _GetOptionValue(arguments, ref i);
                    options.KeySpecified = true;
                    break;
                case "--passphrase":
                    if(options.PassphraseSpecified) { throw new ArgumentException("Option '--passphrase' was specified more than once."); }
                    options.PrivateKeyPassphrase = _GetOptionValue(arguments, ref i);
                    options.PassphraseSpecified = true;
                    break;
                case "--fingerprint":
                    if(options.FingerprintSpecified) { throw new ArgumentException("Option '--fingerprint' was specified more than once."); }
                    options.HostKeyFingerprint = _GetOptionValue(arguments, ref i);
                    options.FingerprintSpecified = true;
                    break;
                case "--timeout":
                    if(options.ConnectTimeout is not null) { throw new ArgumentException("Option '--timeout' was specified more than once."); }
                    options.ConnectTimeout = _ParseTimeout(_GetOptionValue(arguments, ref i));
                    break;
                case "--operation-timeout":
                    if(options.OperationTimeout is not null) { throw new ArgumentException("The SFTP operation timeout was specified more than once."); }
                    options.OperationTimeout = _ParseTimeout(_GetOptionValue(arguments, ref i));
                    break;
                case "--keep-alive":
                case "--keepalive":
                    if(options.KeepAliveInterval is not null) { throw new ArgumentException("Option '--keep-alive' was specified more than once."); }
                    options.KeepAliveInterval = _ParseTimeout(_GetOptionValue(arguments, ref i));
                    break;
                case "--buffer-size":
                    if(options.BufferSizeSpecified) { throw new ArgumentException("Option '--buffer-size' was specified more than once."); }
                    options.BufferSize = _ParseBufferSize(_GetOptionValue(arguments, ref i));
                    options.BufferSizeSpecified = true;
                    break;
                case "--encoding":
                    if(options.EncodingSpecified) { throw new ArgumentException("Option '--encoding' was specified more than once."); }
                    options.EncodingName = _GetOptionValue(arguments, ref i);
                    options.EncodingSpecified = true;
                    break;
                case "--path":
                    if(options.InitialPathSpecified) { throw new ArgumentException("Option '--path' was specified more than once."); }
                    options.InitialPath = _GetOptionValue(arguments, ref i);
                    options.InitialPathSpecified = true;
                    break;
                default:
                    throw new ArgumentException($"Unknown SFTP attachment option '{arguments[i]}'.");
            }
        }

        if(options.Login && (options.UserSpecified || options.PasswordSpecified || options.KeySpecified || options.PassphraseSpecified))
        {
            throw new ArgumentException("--login cannot be combined with explicit authentication options.");
        }
        if(options.PasswordSpecified && !options.UserSpecified) { throw new ArgumentException("--passwd requires --user."); }
        if(options.PassphraseSpecified && !options.KeySpecified) { throw new ArgumentException("--passphrase requires --key."); }
        if(options.PasswordSpecified && options.KeySpecified) { throw new ArgumentException("Password and private-key authentication cannot be combined by attach."); }
        if(options.UserSpecified && string.IsNullOrWhiteSpace(options.UserName)) { throw new ArgumentException("The SFTP username must not be empty."); }
        if(options.KeySpecified && string.IsNullOrWhiteSpace(options.PrivateKeyPath)) { throw new ArgumentException("The SFTP private-key path must not be empty."); }
        if(options.FingerprintSpecified && string.IsNullOrWhiteSpace(options.HostKeyFingerprint)) { throw new ArgumentException("The SFTP host-key fingerprint must not be empty."); }
        if(string.IsNullOrWhiteSpace(options.InitialPath)) { throw new ArgumentException("The initial SFTP path must not be empty."); }

        return options;
    }


    /// <summary>Reads a required value from the user.</summary>
    /// <param name="prompt">The prompt to display to the user.</param>
    /// <param name="interaction">The interaction interface to use for reading input.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>The value entered by the user.</returns>
    private static async Task<string> _ReadRequiredAsync(string prompt, IAttachInteraction interaction, CancellationToken cancellationToken)
    {
        while(true)
        {
            string? value = await interaction.ReadLineAsync(prompt, cancellationToken).ConfigureAwait(false);
            if(value is null) { throw new EndOfStreamException("Input ended while reading SFTP authentication data."); }

            if(!string.IsNullOrWhiteSpace(value)) { return value; }
        }
    }


    /// <summary>Reads a password from the user.</summary>
    /// <param name="prompt">The prompt to display to the user.</param>
    /// <param name="interaction">The interaction interface to use for reading input.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>The password entered by the user.</returns>
    private static async Task<string> _ReadPasswordAsync(string prompt, IAttachInteraction interaction, CancellationToken cancellationToken)
    {
        string? value = await interaction.ReadPasswordAsync(prompt, cancellationToken).ConfigureAwait(false);
        return value ?? throw new EndOfStreamException("Input ended while reading SFTP authentication data.");
    }


    /// <summary>Completes the authentication options by prompting the user for any missing information.</summary>
    /// <param name="options">The authentication options to complete.</param>
    /// <param name="interaction">The interaction interface to use for reading input.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    private static async Task _CompleteAuthenticationAsync(_Options options, IAttachInteraction interaction, CancellationToken cancellationToken)
    {
        if(!options.UserSpecified)
        {
            options.UserName = await _ReadRequiredAsync("Username: ", interaction, cancellationToken).ConfigureAwait(false);
            options.UserSpecified = true;
        }

        if(options.Login || (!options.KeySpecified && !options.PasswordSpecified))
        {
            options.Password = await _ReadPasswordAsync("Password: ", interaction, cancellationToken).ConfigureAwait(false);
            options.PasswordSpecified = true;
        }
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // [interface] IAttacher                                                                                            //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <inheritdoc />
    public string Key
    {
        get { return "sftp"; }
    }


    /// <inheritdoc />
    public async Task<(IAdapter Adapter, IDirectory Directory)> AttachAsync(IReadOnlyList<string> arguments, IAttachInteraction interaction, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(interaction);
        _Options options = _ParseArguments(arguments);
        await _CompleteAuthenticationAsync(options, interaction, cancellationToken).ConfigureAwait(false);

        SftpAttachConfig config = new(options.Host, options.UserName!)
        {
            Port = options.Port,
            Password = options.PasswordSpecified ? options.Password : null,
            PrivateKeyPath = options.PrivateKeyPath,
            PrivateKeyPassphrase = options.PrivateKeyPassphrase,
            HostKeyFingerprint = options.HostKeyFingerprint,
            ConnectTimeout = options.ConnectTimeout,
            OperationTimeout = options.OperationTimeout,
            KeepAliveInterval = options.KeepAliveInterval,
            BufferSize = options.BufferSize,
            EncodingName = options.EncodingName,
            InitialPath = options.InitialPath
        };

        SftpAdapter adapter = config.CreateAdapter();
        try
        {
            return (adapter, adapter.OpenDirectory(options.InitialPath));
        }
        catch { adapter.Dispose(); throw; }
    }


    /// <inheritdoc />
    public void PrintHelp(TextWriter? output = null)
    {
        output ??= Console.Out;
        output.WriteLine("Attaches a file system through SFTP.");
        output.WriteLine();
        output.WriteLine("Usage: attach sftp <host[:port]> [options] [as <name>]");
        output.WriteLine();
        output.WriteLine("Authentication:");
        output.WriteLine("  -a, --login             Asks for username and password.");
        output.WriteLine("      --user NAME         Uses the specified SSH username.");
        output.WriteLine("      --passwd PASSWORD   Uses password authentication.");
        output.WriteLine("      --key PATH          Uses the specified local private key.");
        output.WriteLine("      --passphrase VALUE  Supplies the private-key passphrase.");
        output.WriteLine();
        output.WriteLine("Connection and transfer:");
        output.WriteLine("      --fingerprint VALUE Requires the server's SHA-256 host-key fingerprint.");
        output.WriteLine("      --timeout SECONDS   Sets the connection timeout.");
        output.WriteLine("      --operation-timeout SECONDS Sets the timeout of each SFTP operation.");
        output.WriteLine("      --keep-alive SECONDS Sends SSH keep-alives at this interval.");
        output.WriteLine("      --buffer-size BYTES Sets the maximum SFTP request payload size.");
        output.WriteLine("      --encoding NAME     Uses the specified remote path encoding.");
        output.WriteLine("      --path PATH         Opens PATH as the initial directory.");
        output.WriteLine();
        output.WriteLine("Without --user, the username is requested. Without --key or --passwd, the password is requested.");
        output.WriteLine();
        output.WriteLine("Examples:");
        output.WriteLine("  attach sftp server.example.org --login as server");
        output.WriteLine("  attach sftp server.example.org:2222 --user alex --key /home/alex/.ssh/id_ed25519 as server");
        output.WriteLine("  attach sftp server.example.org --user alex --passwd secret --path /srv/data as data");
    }


    /// <inheritdoc />
    public AttachConfig CreateConfig(IAdapter adapter, IDirectory directory)
    {
        ArgumentNullException.ThrowIfNull(adapter);
        ArgumentNullException.ThrowIfNull(directory);
        SftpAdapter sftpAdapter = adapter as SftpAdapter ?? throw new ArgumentException("The adapter is not an SFTP adapter.", nameof(adapter));
        SftpDirectory sftpDirectory = directory as SftpDirectory ?? throw new ArgumentException("The directory is not an SFTP directory.", nameof(directory));

        if(!ReferenceEquals(sftpDirectory.Adapter, sftpAdapter)) { throw new ArgumentException("The directory does not belong to the specified SFTP adapter.", nameof(directory)); }

        return new SftpAttachConfig(sftpAdapter) { InitialPath = sftpDirectory.Path };
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // [class] _Options                                                                                                 //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Holds the parsed SFTP attachment options.</summary>
    private sealed class _Options
    {
        //////////////////////////////////////////////////////////////////////////////////////////////////////////////////
        // public properties                                                                                            //
        //////////////////////////////////////////////////////////////////////////////////////////////////////////////////

        /// <summary>Gets or initializes the SFTP host name or IP address.</summary>
        public required string Host
        {
            get; init;
        }


        /// <summary>Gets or initializes the SFTP port number.</summary>
        public int Port
        {
            get; init;
        } = 22;


        /// <summary>Gets or sets the SSH username.</summary>
        public string? UserName
        {
            get; set;
        }


        /// <summary>Gets or sets the SSH password.</summary>
        public string? Password
        {
            get; set;
        }


        /// <summary>Gets or sets the local private-key path.</summary>
        public string? PrivateKeyPath
        {
            get; set;
        }


        /// <summary>Gets or sets the private-key passphrase.</summary>
        public string? PrivateKeyPassphrase
        {
            get; set;
        }


        /// <summary>Gets or sets the host key fingerprint.</summary>
        public string? HostKeyFingerprint
        {
            get; set;
        }


        /// <summary>Gets or sets the connection timeout.</summary>
        public TimeSpan? ConnectTimeout
        {
            get; set;
        }


        /// <summary>Gets or sets the SFTP operation timeout.</summary>
        public TimeSpan? OperationTimeout
        {
            get; set;
        }


        /// <summary>Gets or sets the SSH keep-alive interval.</summary>
        public TimeSpan? KeepAliveInterval
        {
            get; set;
        }


        /// <summary>Gets or sets the SFTP buffer size.</summary>
        public uint? BufferSize
        {
            get; set;
        }


        /// <summary>Gets or sets the remote path encoding name.</summary>
        public string? EncodingName
        {
            get; set;
        }


        /// <summary>Gets or sets the initial SFTP path.</summary>
        public string InitialPath
        {
            get; set;
        } = ".";


        /// <summary>Gets or sets whether the --login option was specified.</summary>
        public bool Login
        {
            get; set;
        }


        /// <summary>Gets or sets whether the --user option was specified.</summary>
        public bool UserSpecified
        {
            get; set;
        }


        /// <summary>Gets or sets whether the --passwd option was specified.</summary>
        public bool PasswordSpecified
        {
            get; set;
        }


        /// <summary>Gets or sets whether the --key option was specified.</summary>
        public bool KeySpecified
        {
            get; set;
        }


        /// <summary>Gets or sets whether the --passphrase option was specified.</summary>
        public bool PassphraseSpecified
        {
            get; set;
        }


        /// <summary>Gets or sets whether the --fingerprint option was specified.</summary>
        public bool FingerprintSpecified
        {
            get; set;
        }


        /// <summary>Gets or sets whether the --timeout option was specified.</summary>
        public bool BufferSizeSpecified
        {
            get; set;
        }


        /// <summary>Gets or sets whether the --path option was specified.</summary>
        public bool InitialPathSpecified
        {
            get; set;
        }


        /// <summary>Gets or sets whether the --encoding option was specified.</summary>
        public bool EncodingSpecified
        {
            get; set;
        }
    }
}
