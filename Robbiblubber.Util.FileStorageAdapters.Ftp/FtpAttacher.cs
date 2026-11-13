namespace Robbiblubber.Util.FileStorageAdapters.Ftp;

using System.Globalization;



/// <summary>This class creates initialized FTP adapter attachments.</summary>
public sealed class FtpAttacher: IConfigurableAttacher, IAttacher
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // private static methods                                                                                           //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Parses an FTP endpoint in host[:port] or [IPv6][:port] form.</summary>
    /// <param name="value">The endpoint string to parse.</param>
    /// <returns>Returns a tuple containing the host and port.</returns>
    private static (string Host, int Port) _ParseEndpoint(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);

        string host;
        string? portValue = null;

        if(value[0] == '[')
        {
            int closingBracket = value.IndexOf(']');
            if(closingBracket < 0) { throw new ArgumentException($"Invalid FTP endpoint '{value}'."); }

            host = value[1..closingBracket];
            string remainder = value[(closingBracket + 1)..];

            if(remainder.Length > 0)
            {
                if(remainder[0] != ':' || remainder.Length == 1) { throw new ArgumentException($"Invalid FTP endpoint '{value}'."); }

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

        if(string.IsNullOrWhiteSpace(host)) { throw new ArgumentException($"Invalid FTP endpoint '{value}'."); }
        if(portValue is null) { return (host, -1); }

        if(!int.TryParse(portValue, NumberStyles.None, CultureInfo.InvariantCulture, out int port) || port is < 1 or > 65535) { throw new ArgumentException($"'{portValue}' is not a valid FTP port."); }

        return (host, port);
    }


    /// <summary>Gets an option value and advances the parser position.</summary>
    /// <param name="arguments">The list of arguments.</param>
    /// <param name="index">The current index in the argument list.</param>
    /// <returns>Returns the option value.</returns>
    private static string _GetOptionValue(IReadOnlyList<string> arguments, ref int index)
    {
        if(++index >= arguments.Count) { throw new ArgumentException($"Option '{arguments[index - 1]}' requires a value."); }

        return arguments[index];
    }


    /// <summary>Ensures that a mutually exclusive option group was not specified previously.</summary>
    /// <param name="specified">Whether the option was supplied.</param>
    /// <param name="option">The option being validated.</param>
    /// <param name="group">The mutually exclusive option group.</param>
    private static void _EnsureNotSpecified(bool specified, string option, string group)
    {
        if(specified) { throw new ArgumentException($"Option '{option}' conflicts with another {group} option."); }
    }


    /// <summary>Parses a positive timeout in seconds.</summary>
    /// <param name="value">The timeout value in seconds.</param>
    /// <returns>Returns a <see cref="TimeSpan"/> representing the timeout.</returns>
    private static TimeSpan _ParseTimeout(string value)
    {
        if(!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int seconds) || seconds <= 0 || seconds > int.MaxValue / 1000) { throw new ArgumentException($"'{value}' is not a valid positive timeout in seconds."); }

        return TimeSpan.FromSeconds(seconds);
    }


    /// <summary>Parses FTP attachment parameters.</summary>
    /// <param name="arguments">The list of arguments.</param>
    /// <returns>Returns an <see cref="_Options"/> instance representing the parsed options.</returns>
    private static _Options _ParseArguments(IReadOnlyList<string> arguments)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        if(arguments.Count == 0) { throw new ArgumentException("The FTP host is required.", nameof(arguments)); }
        if(arguments[0].StartsWith("-", StringComparison.Ordinal)) { throw new ArgumentException("The FTP host must be the first attachment argument.", nameof(arguments)); }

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
                    if(options.PasswordSpecified) { throw new ArgumentException("The FTP password was specified more than once."); }
                    options.Password = _GetOptionValue(arguments, ref i);
                    options.PasswordSpecified = true;
                    break;

                case "--nouser":
                case "-N":
                    if(options.NoUser) { throw new ArgumentException("Option '--nouser' was specified more than once."); }
                    options.NoUser = true;
                    break;

                case "--tls":
                case "--explicit-tls":
                    _EnsureNotSpecified(options.SecuritySpecified, arguments[i], "FTP security");
                    options.Security = FtpSecurity.EXPLICIT_TLS;
                    options.SecuritySpecified = true;
                    break;

                case "--implicit-tls":
                    _EnsureNotSpecified(options.SecuritySpecified, arguments[i], "FTP security");
                    options.Security = FtpSecurity.IMPLICIT_TLS;
                    options.SecuritySpecified = true;
                    break;

                case "--passive":
                    _EnsureNotSpecified(options.DataConnectionModeSpecified, arguments[i], "data connection mode");
                    options.DataConnectionMode = FtpDataConnectionMode.PASSIVE;
                    options.DataConnectionModeSpecified = true;
                    break;

                case "--active":
                    _EnsureNotSpecified(options.DataConnectionModeSpecified, arguments[i], "data connection mode");
                    options.DataConnectionMode = FtpDataConnectionMode.ACTIVE;
                    options.DataConnectionModeSpecified = true;
                    break;

                case "--ipv4":
                    _EnsureNotSpecified(options.InternetProtocolSpecified, arguments[i], "internet protocol");
                    options.InternetProtocol = FtpInternetProtocol.IPV4;
                    options.InternetProtocolSpecified = true;
                    break;

                case "--ipv6":
                    _EnsureNotSpecified(options.InternetProtocolSpecified, arguments[i], "internet protocol");
                    options.InternetProtocol = FtpInternetProtocol.IPV6;
                    options.InternetProtocolSpecified = true;
                    break;

                case "--timeout":
                    if(options.Timeout is not null) { throw new ArgumentException("Option '--timeout' was specified more than once."); }
                    options.Timeout = _ParseTimeout(_GetOptionValue(arguments, ref i));
                    break;

                case "--path":
                    if(options.InitialPathSpecified) { throw new ArgumentException("Option '--path' was specified more than once."); }
                    options.InitialPath = _GetOptionValue(arguments, ref i);
                    if(string.IsNullOrWhiteSpace(options.InitialPath)) { throw new ArgumentException("The initial FTP path must not be empty."); }
                    options.InitialPathSpecified = true;
                    break;

                case "--encoding":
                    if(options.EncodingSpecified) { throw new ArgumentException("Option '--encoding' was specified more than once."); }
                    options.EncodingName = _GetOptionValue(arguments, ref i);
                    if(string.IsNullOrWhiteSpace(options.EncodingName)) { throw new ArgumentException("The FTP encoding name must not be empty."); }
                    options.EncodingSpecified = true;
                    break;

                case "--keep-alive":
                case "--keepalive":
                    if(options.SocketKeepAlive) { throw new ArgumentException("Option '--keep-alive' was specified more than once."); }
                    options.SocketKeepAlive = true;
                    break;

                case "--insecure":
                    if(options.AcceptAnyCertificate) { throw new ArgumentException("Option '--insecure' was specified more than once."); }
                    options.AcceptAnyCertificate = true;
                    break;

                case "--check-revocation":
                    if(options.ValidateCertificateRevocation) { throw new ArgumentException("Option '--check-revocation' was specified more than once."); }
                    options.ValidateCertificateRevocation = true;
                    break;

                default:
                    throw new ArgumentException($"Unknown FTP attachment option '{arguments[i]}'.");
            }
        }

        if(options.Login && (options.NoUser || options.UserSpecified || options.PasswordSpecified)) { throw new ArgumentException("--login cannot be combined with --nouser, --user, or --passwd."); }
        if(options.NoUser && (options.UserSpecified || options.PasswordSpecified)) { throw new ArgumentException("--nouser cannot be combined with --user or --passwd."); }
        if(options.PasswordSpecified && !options.UserSpecified) { throw new ArgumentException("--passwd requires --user."); }
        if(options.UserSpecified && string.IsNullOrWhiteSpace(options.UserName)) { throw new ArgumentException("The FTP username must not be empty."); }
        if(options.Security == FtpSecurity.NONE && (options.AcceptAnyCertificate || options.ValidateCertificateRevocation)) { throw new ArgumentException("--insecure and --check-revocation require --tls or --implicit-tls."); }
        if(options.AcceptAnyCertificate && options.ValidateCertificateRevocation) { throw new ArgumentException("--insecure cannot be combined with --check-revocation."); }

        return options;
    }


    /// <summary>Reads a non-empty FTP username.</summary>
    /// <param name="interaction">The interaction interface.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>Returns the FTP username.</returns>
    private static async Task<string> _ReadUserNameAsync(IAttachInteraction interaction, CancellationToken cancellationToken)
    {
        while(true)
        {
            string? value = await interaction.ReadLineAsync("Username: ", cancellationToken).ConfigureAwait(false);
            if(value is null) { throw new EndOfStreamException("Input ended while reading the FTP username."); }
            if(!string.IsNullOrWhiteSpace(value)) { return value; }
        }
    }


    /// <summary>Reads an FTP password.</summary>
    /// <param name="interaction">The interaction interface.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>Returns the FTP password.</returns>
    private static async Task<string> _ReadPasswordAsync(IAttachInteraction interaction, CancellationToken cancellationToken)
    {
        string? value = await interaction.ReadPasswordAsync("Password: ", cancellationToken).ConfigureAwait(false);
        return value ?? throw new EndOfStreamException("Input ended while reading the FTP password.");
    }


    /// <summary>Asks whether FTP authentication should be used.</summary>
    /// <param name="interaction">The interaction interface.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>Returns <c>true</c> if authentication should be used, otherwise returns <c>false</c>.</returns>
    private static async Task<bool> _ConfirmAuthenticationAsync(IAttachInteraction interaction, CancellationToken cancellationToken)
    {
        while(true)
        {
            string? value = await interaction.ReadLineAsync("Authenticate? [y/N]: ", cancellationToken).ConfigureAwait(false);
            if(value is null) { throw new EndOfStreamException("Input ended while selecting FTP authentication."); }

            switch(value.Trim().ToLowerInvariant())
            {
                case "":
                case "n":
                case "no":
                case "nein":
                    return false;

                case "y":
                case "yes":
                case "j":
                case "ja":
                    return true;
            }
        }
    }


    /// <summary>Completes optional FTP authentication arguments interactively.</summary>
    /// <param name="options">The FTP options.</param>
    /// <param name="interaction">The interaction interface.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>Returns a task that represents the asynchronous operation.</returns>
    private static async Task _CompleteAuthenticationAsync(_Options options, IAttachInteraction interaction, CancellationToken cancellationToken)
    {
        bool authenticate = options.Login || options.UserSpecified;

        if(!authenticate && !options.NoUser)
        {
            authenticate = await _ConfirmAuthenticationAsync(interaction, cancellationToken).ConfigureAwait(false);
        }

        if(!authenticate) { return; }

        if(!options.UserSpecified)
        {
            options.UserName = await _ReadUserNameAsync(interaction, cancellationToken).ConfigureAwait(false);
            options.UserSpecified = true;
        }

        if(!options.PasswordSpecified)
        {
            options.Password = await _ReadPasswordAsync(interaction, cancellationToken).ConfigureAwait(false);
            options.PasswordSpecified = true;
        }
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // [interface] IAttacher                                                                                            //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <inheritdoc />
    public string Key
    {
        get { return "ftp"; }
    }


    /// <inheritdoc />
    public async Task<(IAdapter Adapter, IDirectory Directory)> AttachAsync(IReadOnlyList<string> arguments, IAttachInteraction interaction, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        ArgumentNullException.ThrowIfNull(interaction);
        cancellationToken.ThrowIfCancellationRequested();

        _Options options = _ParseArguments(arguments);
        await _CompleteAuthenticationAsync(options, interaction, cancellationToken).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();

        FtpAttachConfig config = new(options.Host) { Security = options.Security,
                                                     DataConnectionMode = options.DataConnectionMode,
                                                     InternetProtocol = options.InternetProtocol,
                                                     ConnectTimeout = options.Timeout,
                                                     ReadTimeout = options.Timeout,
                                                     WriteTimeout = options.Timeout,
                                                     DataConnectionConnectTimeout = options.Timeout,
                                                     DataConnectionReadTimeout = options.Timeout,
                                                     DataConnectionWriteTimeout = options.Timeout,
                                                     SocketKeepAlive = options.SocketKeepAlive,
                                                     AcceptAnyCertificate = options.AcceptAnyCertificate,
                                                     ValidateCertificateRevocation = options.ValidateCertificateRevocation,
                                                     EncodingName = options.EncodingName,
                                                     Port = options.Port,
                                                     UserName = options.UserSpecified ? options.UserName : null,
                                                     Password = options.UserSpecified ? options.Password : null,
                                                     InitialPath = options.InitialPath };

        FtpAdapter adapter = config.CreateAdapter();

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

        output.WriteLine("Attaches an FTP or FTPS server.");
        output.WriteLine();
        output.WriteLine("Usage: attach ftp <host[:port]> [options] [as <name>]");
        output.WriteLine();
        output.WriteLine("Authentication:");
        output.WriteLine("  -a, --login           Asks for username and password.");
        output.WriteLine("      --user NAME       Uses NAME; asks for the password when omitted.");
        output.WriteLine("      --passwd PASSWORD Uses the specified password.");
        output.WriteLine("  -N, --nouser          Attaches anonymously without asking.");
        output.WriteLine();
        output.WriteLine("Security:");
        output.WriteLine("      --tls             Uses explicit TLS.");
        output.WriteLine("      --explicit-tls    Uses explicit TLS.");
        output.WriteLine("      --implicit-tls    Uses implicit TLS; defaults to port 990.");
        output.WriteLine("      --insecure        Accepts any server certificate.");
        output.WriteLine("      --check-revocation Checks certificate revocation.");
        output.WriteLine();
        output.WriteLine("Connection:");
        output.WriteLine("      --passive         Uses passive data connections (default).");
        output.WriteLine("      --active          Uses active data connections.");
        output.WriteLine("      --ipv4            Uses IPv4 only.");
        output.WriteLine("      --ipv6            Uses IPv6 only.");
        output.WriteLine("      --timeout SECONDS Sets the connection and transfer timeouts.");
        output.WriteLine("      --keep-alive      Enables TCP keep-alive.");
        output.WriteLine("      --encoding NAME   Uses the specified FTP encoding.");
        output.WriteLine("      --path PATH       Opens PATH as the initial directory.");
        output.WriteLine();
        output.WriteLine("Without authentication arguments, the command asks whether credentials");
        output.WriteLine("should be used. --insecure should only be used deliberately.");
        output.WriteLine();
        output.WriteLine("Examples:");
        output.WriteLine("  attach ftp ftp.example.org --login as files");
        output.WriteLine("  attach ftp ftp.example.org --tls --user max as secure");
        output.WriteLine("  attach ftp ftp.example.org:990 --implicit-tls --login");
        output.WriteLine("  attach ftp ftp.example.org --nouser --path /pub as public");
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // [interface] IConfigurableAttacher                                                                                //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <inheritdoc />
    public AttachConfig CreateConfig(IAdapter adapter, IDirectory directory)
    {
        ArgumentNullException.ThrowIfNull(adapter);
        ArgumentNullException.ThrowIfNull(directory);

        FtpAdapter ftpAdapter = adapter as FtpAdapter ?? throw new ArgumentException("The adapter is not an FTP adapter.", nameof(adapter));
        FtpDirectory ftpDirectory = directory as FtpDirectory ?? throw new ArgumentException("The directory is not an FTP directory.", nameof(directory));

        if(!ReferenceEquals(ftpDirectory._Adapter, ftpAdapter)) { throw new ArgumentException("The directory does not belong to the specified FTP adapter.", nameof(directory)); }

        return new FtpAttachConfig(ftpAdapter) { InitialPath = ftpDirectory.Path };
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // [class] _Options                                                                                                 //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Contains parsed FTP attachment arguments.</summary>
    private sealed class _Options
    {
        //////////////////////////////////////////////////////////////////////////////////////////////////////////////////
        // public properties                                                                                            //
        //////////////////////////////////////////////////////////////////////////////////////////////////////////////////

        /// <summary>Gets the FTP host.</summary>
        public required string Host
        {
            get; init;
        }


        /// <summary>Gets the FTP port; -1 if not specified.</summary>
        public int Port
        {
            get; init;
        } = -1;


        /// <summary>Gets the FTP username; null if not specified.</summary>
        public string? UserName
        {
            get; set;
        }


        /// <summary>Gets the FTP password; null if not specified.</summary>
        public string? Password
        {
            get; set;
        }


        /// <summary>Gets whether the FTP username was specified.</summary>
        public bool UserSpecified
        {
            get; set;
        }


        /// <summary>Gets whether the FTP password was specified.</summary>
        public bool PasswordSpecified
        {
            get; set;
        }


        /// <summary>Gets whether the FTP username should be omitted.</summary>
        public bool NoUser
        {
            get; set;
        }


        /// <summary>Gets whether the FTP login option was specified.</summary>
        public bool Login
        {
            get; set;
        }


        /// <summary>Gets or sets the FTP security mode.</summary>
        public FtpSecurity Security
        {
            get; set;
        } = FtpSecurity.NONE;


        /// <summary>Gets whether the FTP security mode was specified.</summary>
        public bool SecuritySpecified
        {
            get; set;
        }


        /// <summary>Gets or sets how FTP data connections are established.</summary>
        public FtpDataConnectionMode DataConnectionMode
        {
            get; set;
        } = FtpDataConnectionMode.PASSIVE;


        /// <summary>Gets whether the FTP data connection mode was specified.</summary>
        public bool DataConnectionModeSpecified
        {
            get; set;
        }


        /// <summary>Gets or sets the allowed IP protocol versions.</summary>
        public FtpInternetProtocol InternetProtocol
        {
            get; set;
        } = FtpInternetProtocol.ANY;


        /// <summary>Gets whether the FTP internet protocol was specified.</summary>
        public bool InternetProtocolSpecified
        {
            get; set;
        }


        /// <summary>Gets or sets the timeout for FTP connections and transfers.</summary>
        public TimeSpan? Timeout
        {
            get; set;
        }


        /// <summary>Gets or sets the initial FTP path.</summary>
        public string InitialPath
        {
            get; set;
        } = ".";


        /// <summary>Gets whether the initial FTP path was specified.</summary>
        public bool InitialPathSpecified
        {
            get; set;
        }


        /// <summary>Gets or sets the FTP encoding name.</summary>
        public string? EncodingName
        {
            get; set;
        }


        /// <summary>Gets whether the FTP encoding name was specified.</summary>
        public bool EncodingSpecified
        {
            get; set;
        }


        /// <summary>Gets or sets whether TCP keep-alive is enabled.</summary>
        public bool SocketKeepAlive
        {
            get; set;
        }


        /// <summary>Gets or sets whether any server certificate is accepted.</summary>
        public bool AcceptAnyCertificate
        {
            get; set;
        }


        /// <summary>Gets or sets whether certificate revocation is checked.</summary>
        public bool ValidateCertificateRevocation
        {
            get; set;
        }
    }
}
