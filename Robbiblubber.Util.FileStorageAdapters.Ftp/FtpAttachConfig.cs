namespace Robbiblubber.Util.FileStorageAdapters.Ftp;

using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;

using FluentFTP;



/// <summary>This class provides a serializable FTP attachment configuration.</summary>
public sealed class FtpAttachConfig: AttachConfig
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // public constants                                                                                                 //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>The current serialized FTP configuration format version.</summary>
    public const int CURRENT_FORMAT_VERSION = 1;



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // constructors                                                                                                     //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Creates a new FTP attachment configuration.</summary>
    /// <param name="host">The FTP host name or IP address.</param>
    public FtpAttachConfig(string host)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(host);
        Host = host;
    }


    /// <summary>Creates a configuration from an existing FTP adapter.</summary>
    /// <param name="adapter">The FTP adapter.</param>
    public FtpAttachConfig(FtpAdapter adapter)
    {
        ArgumentNullException.ThrowIfNull(adapter);

        adapter._Execute(client =>
        {
            Host = client.Host;
            Port = client.Port;
            UserName = client.Credentials?.UserName;
            Password = client.Credentials?.Password;
            Security = _GetSecurity(client.Config.EncryptionMode);
            DataConnectionMode = client.Config.DataConnectionType == FtpDataConnectionType.AutoActive
                ? FtpDataConnectionMode.ACTIVE
                : FtpDataConnectionMode.PASSIVE;
            InternetProtocol = client.Config.InternetProtocolVersions switch
            {
                FtpIpVersion.IPv4 => FtpInternetProtocol.IPV4,
                FtpIpVersion.IPv6 => FtpInternetProtocol.IPV6,
                _ => FtpInternetProtocol.ANY
            };
            ConnectTimeout = _GetTimeSpan(client.Config.ConnectTimeout);
            ReadTimeout = _GetTimeSpan(client.Config.ReadTimeout);
            WriteTimeout = _GetTimeSpan(client.Config.WriteTimeout);
            DataConnectionConnectTimeout = _GetTimeSpan(client.Config.DataConnectionConnectTimeout);
            DataConnectionReadTimeout = _GetTimeSpan(client.Config.DataConnectionReadTimeout);
            DataConnectionWriteTimeout = _GetTimeSpan(client.Config.DataConnectionWriteTimeout);
            SocketKeepAlive = client.Config.SocketKeepAlive;
            AcceptAnyCertificate = client.Config.ValidateAnyCertificate;
            ValidateCertificateRevocation = client.Config.ValidateCertificateRevocation;
            EncodingName = client.Encoding.WebName;
            return true;
        });

        InitialPath = adapter._WorkingDirectory;
        _Validate();
    }


    /// <summary>Creates a configuration from its JSON representation.</summary>
    /// <param name="data">The serialized FTP attachment configuration.</param>
    public FtpAttachConfig(JsonObject data): base(data)
    {
        if(!string.Equals(GetAdapterKey(data), "ftp", StringComparison.OrdinalIgnoreCase))
        {
            throw new FormatException("The attachment configuration is not an FTP configuration.");
        }

        int formatVersion = _GetOptionalInt(data, "formatVersion") ?? CURRENT_FORMAT_VERSION;
        if(formatVersion != CURRENT_FORMAT_VERSION)
        {
            throw new FormatException($"Unsupported FTP attachment configuration format version '{formatVersion}'.");
        }

        Host = _GetRequiredString(data, "host");
        Port = _GetOptionalInt(data, "port") ?? -1;
        UserName = _GetOptionalString(data, "userName");
        Password = _GetOptionalString(data, "password");
        InitialPath = _GetOptionalString(data, "initialPath") ?? ".";
        Security = _GetEnum(data, "security", FtpSecurity.NONE);
        DataConnectionMode = _GetEnum(data, "dataConnectionMode", FtpDataConnectionMode.PASSIVE);
        InternetProtocol = _GetEnum(data, "internetProtocol", FtpInternetProtocol.ANY);
        ConnectTimeout = _GetTimeSpan(data, "connectTimeout");
        ReadTimeout = _GetTimeSpan(data, "readTimeout");
        WriteTimeout = _GetTimeSpan(data, "writeTimeout");
        DataConnectionConnectTimeout = _GetTimeSpan(data, "dataConnectionConnectTimeout");
        DataConnectionReadTimeout = _GetTimeSpan(data, "dataConnectionReadTimeout");
        DataConnectionWriteTimeout = _GetTimeSpan(data, "dataConnectionWriteTimeout");
        SocketKeepAlive = _GetOptionalBoolean(data, "socketKeepAlive") ?? false;
        AcceptAnyCertificate = _GetOptionalBoolean(data, "acceptAnyCertificate") ?? false;
        ValidateCertificateRevocation = _GetOptionalBoolean(data, "validateCertificateRevocation") ?? false;
        EncodingName = _GetOptionalString(data, "encodingName");

        _Validate();
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // private static methods                                                                                           //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Gets a required string property from a JSON object.</summary>
    /// <param name="data">The JSON object containing the configuration.</param>
    /// <param name="name">The JSON property name.</param>
    /// <returns>The nonempty property value.</returns>
    private static string _GetRequiredString(JsonObject data, string name)
    {
        string? value = _GetOptionalString(data, name);
        if(string.IsNullOrWhiteSpace(value)) { throw new FormatException($"Property '{name}' must contain a value."); }
        return value;
    }


    /// <summary>Gets an optional string property from a JSON object.</summary>
    /// <param name="data">The JSON object containing the configuration.</param>
    /// <param name="name">The JSON property name.</param>
    /// <returns>The property value, or null when absent.</returns>
    private static string? _GetOptionalString(JsonObject data, string name)
    {
        JsonNode? node = data[name];
        if(node is null) { return null; }

        try
        {
            return node.GetValue<string>();
        }
        catch(Exception ex) when(ex is InvalidOperationException or FormatException)
        {
            throw new FormatException($"Property '{name}' has an invalid value.", ex);
        }
    }


    /// <summary>Gets an optional integer property from a JSON object.</summary>
    /// <param name="data">The JSON object containing the configuration.</param>
    /// <param name="name">The JSON property name.</param>
    /// <returns>The property value, or null when absent.</returns>
    private static int? _GetOptionalInt(JsonObject data, string name)
    {
        JsonNode? node = data[name];
        if(node is null) { return null; }

        try
        {
            return node.GetValue<int>();
        }
        catch(Exception ex) when(ex is InvalidOperationException or FormatException)
        {
            throw new FormatException($"Property '{name}' has an invalid value.", ex);
        }
    }


    /// <summary>Gets an optional Boolean property from a JSON object.</summary>
    /// <param name="data">The JSON object containing the configuration.</param>
    /// <param name="name">The JSON property name.</param>
    /// <returns>The property value, or null when absent.</returns>
    private static bool? _GetOptionalBoolean(JsonObject data, string name)
    {
        JsonNode? node = data[name];
        if(node is null) { return null; }

        try
        {
            return node.GetValue<bool>();
        }
        catch(Exception ex) when(ex is InvalidOperationException or FormatException)
        {
            throw new FormatException($"Property '{name}' has an invalid value.", ex);
        }
    }


    /// <summary>Gets an enum property from a JSON object.</summary>
    /// <param name="data">The JSON object containing the configuration.</param>
    /// <param name="name">The JSON property name.</param>
    /// <param name="defaultValue">The value returned when the property is absent.</param>
    /// <typeparam name="T">The enum type.</typeparam>
    /// <returns>The parsed enum value, or the default value when the property is absent.</returns>
    private static T _GetEnum<T>(JsonObject data, string name, T defaultValue) where T: struct, Enum
    {
        string? value = _GetOptionalString(data, name);
        if(value is null) { return defaultValue; }

        if(!Enum.TryParse(value, true, out T result) || !Enum.IsDefined(typeof(T), result))
        {
            throw new FormatException($"Property '{name}' contains unsupported value '{value}'.");
        }

        return result;
    }


    /// <summary>Gets an optional time span property from a JSON object.</summary>
    /// <param name="data">The JSON object containing the configuration.</param>
    /// <param name="name">The JSON property name.</param>
    /// <returns>The timeout, or null when no timeout is configured.</returns>
    private static TimeSpan? _GetTimeSpan(JsonObject data, string name)
    {
        string? value = _GetOptionalString(data, name);
        if(value is null) { return null; }

        if(!TimeSpan.TryParseExact(value, "c", CultureInfo.InvariantCulture, out TimeSpan result))
        {
            throw new FormatException($"Property '{name}' does not contain a valid time span.");
        }

        return result;
    }


    /// <summary>Converts a positive FluentFTP timeout and maps its special default values to no override.</summary>
    /// <param name="milliseconds">The timeout in milliseconds.</param>
    /// <returns>The timeout, or null when no timeout is configured.</returns>
    private static TimeSpan? _GetTimeSpan(int milliseconds)
    {
        return milliseconds > 0 ? TimeSpan.FromMilliseconds(milliseconds) : null;
    }


    /// <summary>Serializes an optional time span.</summary>
    /// <param name="value">The value to convert or validate.</param>
    /// <returns>The timeout as a JSON value, or null when no timeout is configured.</returns>
    private static JsonNode? _SerializeTimeSpan(TimeSpan? value)
    {
        return value is TimeSpan time
            ? JsonValue.Create(time.ToString("c", CultureInfo.InvariantCulture))
            : null;
    }


    /// <summary>Maps FluentFTP security configuration to the public adapter configuration.</summary>
    /// <param name="value">The value to convert or validate.</param>
    /// <returns>The adapter security mode corresponding to the FTP encryption mode.</returns>
    private static FtpSecurity _GetSecurity(FtpEncryptionMode value)
    {
        return value switch
        {
            FtpEncryptionMode.None => FtpSecurity.NONE,
            FtpEncryptionMode.Implicit => FtpSecurity.IMPLICIT_TLS,
            _ => FtpSecurity.EXPLICIT_TLS
        };
    }


    /// <summary>Ensures that an optional timeout can be represented by FluentFTP.</summary>
    /// <param name="value">The value to convert or validate.</param>
    /// <param name="name">The JSON property name.</param>
    private static void _ValidateTimeout(TimeSpan? value, string name)
    {
        if(value is not TimeSpan timeout) { return; }

        double milliseconds = timeout.TotalMilliseconds;
        if(double.IsNaN(milliseconds) || double.IsInfinity(milliseconds) || milliseconds <= 0 || milliseconds > int.MaxValue)
        {
            throw new ArgumentOutOfRangeException(name, value, "The timeout must be greater than zero and no greater than Int32.MaxValue milliseconds.");
        }
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // private methods                                                                                                  //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Ensures that this configuration contains valid values.</summary>
    private void _Validate()
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(Host);
        ArgumentException.ThrowIfNullOrWhiteSpace(InitialPath);

        if(Port != -1 && Port is < 1 or > 65535)
        {
            throw new ArgumentOutOfRangeException(nameof(Port), Port, "The FTP port must be -1 or between 1 and 65535.");
        }

        if(UserName is not null && string.IsNullOrWhiteSpace(UserName))
        {
            throw new ArgumentException("The FTP username must not be empty.", nameof(UserName));
        }
        if(UserName is null && Password is not null)
        {
            throw new ArgumentException("An FTP password requires a username.", nameof(Password));
        }
        if(Security == FtpSecurity.NONE && (AcceptAnyCertificate || ValidateCertificateRevocation))
        {
            throw new ArgumentException("Certificate options require an FTPS security mode.");
        }
        if(AcceptAnyCertificate && ValidateCertificateRevocation)
        {
            throw new ArgumentException("Accepting any certificate cannot be combined with certificate revocation validation.");
        }
        if(EncodingName is not null && string.IsNullOrWhiteSpace(EncodingName))
        {
            throw new ArgumentException("The FTP encoding name must not be empty.", nameof(EncodingName));
        }

        if(!Enum.IsDefined(typeof(FtpSecurity), Security))
        {
            throw new ArgumentOutOfRangeException(nameof(Security), Security, "Unsupported FTP security mode.");
        }
        if(!Enum.IsDefined(typeof(FtpDataConnectionMode), DataConnectionMode))
        {
            throw new ArgumentOutOfRangeException(nameof(DataConnectionMode), DataConnectionMode, "Unsupported FTP data connection mode.");
        }
        if(!Enum.IsDefined(typeof(FtpInternetProtocol), InternetProtocol))
        {
            throw new ArgumentOutOfRangeException(nameof(InternetProtocol), InternetProtocol, "Unsupported FTP internet protocol.");
        }

        _ValidateTimeout(ConnectTimeout, nameof(ConnectTimeout));
        _ValidateTimeout(ReadTimeout, nameof(ReadTimeout));
        _ValidateTimeout(WriteTimeout, nameof(WriteTimeout));
        _ValidateTimeout(DataConnectionConnectTimeout, nameof(DataConnectionConnectTimeout));
        _ValidateTimeout(DataConnectionReadTimeout, nameof(DataConnectionReadTimeout));
        _ValidateTimeout(DataConnectionWriteTimeout, nameof(DataConnectionWriteTimeout));
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // public properties                                                                                                //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <inheritdoc />
    public override string AdapterKey
    {
        get { return "ftp"; }
    }


    /// <summary>Gets or sets the FTP host name or IP address.</summary>
    public string Host
    {
        get; set;
    } = string.Empty;


    /// <summary>Gets or sets the FTP port, or -1 to use the protocol default.</summary>
    public int Port
    {
        get; set;
    } = -1;


    /// <summary>Gets or sets the optional FTP username.</summary>
    public string? UserName
    {
        get; set;
    }


    /// <summary>Gets or sets the optional FTP password.</summary>
    public string? Password
    {
        get; set;
    }


    /// <inheritdoc />
    public override string InitialPath
    {
        get; set;
    } = ".";


    /// <summary>Gets or sets how the FTP connection is secured.</summary>
    public FtpSecurity Security
    {
        get; set;
    } = FtpSecurity.NONE;


    /// <summary>Gets or sets how FTP data connections are established.</summary>
    public FtpDataConnectionMode DataConnectionMode
    {
        get; set;
    } = FtpDataConnectionMode.PASSIVE;


    /// <summary>Gets or sets the allowed IP protocol versions.</summary>
    public FtpInternetProtocol InternetProtocol
    {
        get; set;
    } = FtpInternetProtocol.ANY;


    /// <summary>Gets or sets the timeout for establishing the FTP control connection.</summary>
    public TimeSpan? ConnectTimeout
    {
        get; set;
    }


    /// <summary>Gets or sets the timeout for reading from the FTP control connection.</summary>
    public TimeSpan? ReadTimeout
    {
        get; set;
    }


    /// <summary>Gets or sets the timeout for writing to the FTP control connection.</summary>
    public TimeSpan? WriteTimeout
    {
        get; set;
    }


    /// <summary>Gets or sets the timeout for establishing an FTP data connection.</summary>
    public TimeSpan? DataConnectionConnectTimeout
    {
        get; set;
    }


    /// <summary>Gets or sets the timeout for reading from an FTP data connection.</summary>
    public TimeSpan? DataConnectionReadTimeout
    {
        get; set;
    }


    /// <summary>Gets or sets the timeout for writing to an FTP data connection.</summary>
    public TimeSpan? DataConnectionWriteTimeout
    {
        get; set;
    }


    /// <summary>Gets or sets whether TCP keep-alive is enabled.</summary>
    public bool SocketKeepAlive
    {
        get; set;
    }


    /// <summary>Gets or sets whether any FTPS server certificate is accepted.</summary>
    public bool AcceptAnyCertificate
    {
        get; set;
    }


    /// <summary>Gets or sets whether the FTPS server certificate revocation list is checked.</summary>
    public bool ValidateCertificateRevocation
    {
        get; set;
    }


    /// <summary>Gets or sets the optional encoding name used for FTP commands and file names.</summary>
    public string? EncodingName
    {
        get; set;
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // public methods                                                                                                   //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <inheritdoc />
    public override FtpAdapter CreateAdapter()
    {
        _Validate();

        FtpAdapterOptions options = new()
        {
            Security = Security,
            DataConnectionMode = DataConnectionMode,
            InternetProtocol = InternetProtocol,
            ConnectTimeout = ConnectTimeout,
            ReadTimeout = ReadTimeout,
            WriteTimeout = WriteTimeout,
            DataConnectionConnectTimeout = DataConnectionConnectTimeout,
            DataConnectionReadTimeout = DataConnectionReadTimeout,
            DataConnectionWriteTimeout = DataConnectionWriteTimeout,
            SocketKeepAlive = SocketKeepAlive,
            AcceptAnyCertificate = AcceptAnyCertificate,
            ValidateCertificateRevocation = ValidateCertificateRevocation,
            EncodingName = EncodingName
        };

        return UserName is null
            ? new FtpAdapter(Host, Port, options)
            : new FtpAdapter(Host, Port, UserName, Password, options);
    }


    /// <inheritdoc />
    public override JsonObject Serialize()
    {
        _Validate();

        return new JsonObject
        {
            [ADAPTER_PROPERTY_NAME] = AdapterKey,
            ["formatVersion"] = CURRENT_FORMAT_VERSION,
            ["host"] = Host,
            ["port"] = Port,
            ["userName"] = UserName,
            ["password"] = Password,
            ["initialPath"] = InitialPath,
            ["security"] = Security.ToString(),
            ["dataConnectionMode"] = DataConnectionMode.ToString(),
            ["internetProtocol"] = InternetProtocol.ToString(),
            ["connectTimeout"] = _SerializeTimeSpan(ConnectTimeout),
            ["readTimeout"] = _SerializeTimeSpan(ReadTimeout),
            ["writeTimeout"] = _SerializeTimeSpan(WriteTimeout),
            ["dataConnectionConnectTimeout"] = _SerializeTimeSpan(DataConnectionConnectTimeout),
            ["dataConnectionReadTimeout"] = _SerializeTimeSpan(DataConnectionReadTimeout),
            ["dataConnectionWriteTimeout"] = _SerializeTimeSpan(DataConnectionWriteTimeout),
            ["socketKeepAlive"] = SocketKeepAlive,
            ["acceptAnyCertificate"] = AcceptAnyCertificate,
            ["validateCertificateRevocation"] = ValidateCertificateRevocation,
            ["encodingName"] = EncodingName
        };
    }
}
