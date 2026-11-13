namespace Robbiblubber.Util.FileStorageAdapters.Ssh;

using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;



/// <summary>This class provides a serializable SFTP attachment configuration.</summary>
public sealed class SftpAttachConfig: AttachConfig
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // public constants                                                                                                 //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>The current serialized SFTP configuration format version.</summary>
    public const int CURRENT_FORMAT_VERSION = 1;



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // private static methods                                                                                           //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Gets an optional string property from a JSON object.</summary>
    /// <param name="data">The JSON object.</param>
    /// <param name="name">The name of the property.</param>
    /// <returns>Returns the string value of the property, or <c>null</c> if the property is not present.</returns>
    private static string? _GetOptionalString(JsonObject data, string name)
    {
        JsonNode? node = data[name];
        if(node is null) { return null; }

        try
        {
            return node.GetValue<string>();
        }
        catch(Exception ex) when(ex is InvalidOperationException or FormatException) { throw new FormatException($"Property '{name}' has an invalid value.", ex); }
    }


    /// <summary>Gets a required string property from a JSON object.</summary>
    /// <param name="data">The JSON object.</param>
    /// <param name="name">The name of the property.</param>
    /// <returns>Returns the string value of the property.</returns>
    private static string _GetRequiredString(JsonObject data, string name)
    {
        string? value = _GetOptionalString(data, name);
        if(string.IsNullOrWhiteSpace(value)) { throw new FormatException($"Property '{name}' must contain a value."); }

        return value;
    }


    /// <summary>Gets an optional integer property from a JSON object.</summary>
    /// <param name="data">The JSON object.</param>
    /// <param name="name">The name of the property.</param>
    /// <returns>Returns the integer value of the property, or <c>null</c> if the property is not present.</returns>
    private static int? _GetOptionalInt(JsonObject data, string name)
    {
        JsonNode? node = data[name];
        if(node is null) { return null; }

        try
        {
            return node.GetValue<int>();
        }
        catch(Exception ex) when(ex is InvalidOperationException or FormatException or OverflowException) { throw new FormatException($"Property '{name}' has an invalid value.", ex); }
    }


    /// <summary>Gets an optional unsigned integer property from a JSON object.</summary>
    /// <param name="data">The JSON object.</param>
    /// <param name="name">The name of the property.</param>
    /// <returns>Returns the unsigned integer value of the property, or <c>null</c> if the property is not present.</returns>
    private static uint? _GetOptionalUInt(JsonObject data, string name)
    {
        JsonNode? node = data[name];
        if(node is null) { return null; }

        try
        {
            return node.GetValue<uint>();
        }
        catch(Exception ex) when(ex is InvalidOperationException or FormatException or OverflowException) { throw new FormatException($"Property '{name}' has an invalid value.", ex); }
    }


    /// <summary>Gets an optional time span property from a JSON object.</summary>
    /// <param name="data">The JSON object containing the configuration.</param>
    /// <param name="name">The JSON property name.</param>
    /// <returns>The timeout, or null when no timeout is configured.</returns>
    private static TimeSpan? _GetTimeSpan(JsonObject data, string name)
    {
        string? value = _GetOptionalString(data, name);
        if(value is null) { return null; }

        if(!TimeSpan.TryParseExact(value, "c", CultureInfo.InvariantCulture, out TimeSpan result)) { throw new FormatException($"Property '{name}' does not contain a valid time span."); }

        return result;
    }


    /// <summary>Serializes a time span value to a JSON node.</summary>
    /// <param name="value">The time span value.</param>
    /// <returns>Returns a JSON node representing the time span value, or <c>null</c> if the value is <c>null</c>.</returns>
    private static JsonNode? _SerializeTimeSpan(TimeSpan? value)
    {
        return value is TimeSpan time ? JsonValue.Create(time.ToString("c", CultureInfo.InvariantCulture)) : null;
    }


    /// <summary>Validates a timeout value.</summary>
    /// <param name="value">The timeout value.</param>
    /// <param name="name">The name of the timeout parameter.</param>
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

    /// <summary>Validates the configuration.</summary>
    private void _Validate()
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(Host);
        ArgumentException.ThrowIfNullOrWhiteSpace(UserName);
        ArgumentException.ThrowIfNullOrWhiteSpace(InitialPath);

        if(Port is < 1 or > 65535) { throw new ArgumentOutOfRangeException(nameof(Port)); }
        if(Password is null && PrivateKeyPath is null) { throw new ArgumentException("Password or private-key authentication must be configured."); }
        if(PrivateKeyPath is not null && string.IsNullOrWhiteSpace(PrivateKeyPath)) { throw new ArgumentException("The private-key path must not be empty.", nameof(PrivateKeyPath)); }
        if(PrivateKeyPassphrase is not null && PrivateKeyPath is null) { throw new ArgumentException("A private-key passphrase requires a private-key path.", nameof(PrivateKeyPassphrase)); }
        if(HostKeyFingerprint is not null && string.IsNullOrWhiteSpace(HostKeyFingerprint)) { throw new ArgumentException("The host-key fingerprint must not be empty.", nameof(HostKeyFingerprint)); }
        if(BufferSize == 0) { throw new ArgumentOutOfRangeException(nameof(BufferSize)); }
        if(EncodingName is not null)
        {
            try
            {
                _ = Encoding.GetEncoding(EncodingName);
            }
            catch(Exception ex) when(ex is ArgumentException or NotSupportedException) { throw new ArgumentException($"Encoding '{EncodingName}' is not supported.", nameof(EncodingName), ex); }
        }

        _ValidateTimeout(ConnectTimeout, nameof(ConnectTimeout));
        _ValidateTimeout(OperationTimeout, nameof(OperationTimeout));
        _ValidateTimeout(KeepAliveInterval, nameof(KeepAliveInterval));
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // constructors                                                                                                     //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Creates a new SFTP attachment configuration.</summary>
    /// <param name="host">The hostname or IP address of the server.</param>
    /// <param name="userName">The username for authentication.</param>
    public SftpAttachConfig(string host, string userName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(host);
        ArgumentException.ThrowIfNullOrWhiteSpace(userName);
        Host = host;
        UserName = userName;
    }


    /// <summary>Creates a configuration from an existing SFTP adapter.</summary>
    /// <param name="adapter">The adapter that owns the element.</param>
    public SftpAttachConfig(SftpAdapter adapter)
    {
        ArgumentNullException.ThrowIfNull(adapter);
        Host = adapter._Host;
        Port = adapter._Port;
        UserName = adapter._UserName;
        Password = adapter._Password;
        PrivateKeyPath = adapter._PrivateKeyPath;
        PrivateKeyPassphrase = adapter._PrivateKeyPassphrase;
        HostKeyFingerprint = adapter._HostKeyFingerprint;
        ConnectTimeout = adapter._ConnectTimeout;
        OperationTimeout = adapter._OperationTimeout;
        KeepAliveInterval = adapter._KeepAliveInterval;
        BufferSize = adapter._BufferSize;
        EncodingName = adapter._Encoding.WebName;
        InitialPath = adapter._WorkingDirectory;
        _Validate();
    }


    /// <summary>Creates a configuration from its JSON representation.</summary>
    /// <param name="data">The JSON object containing the configuration.</param>
    public SftpAttachConfig(JsonObject data): base(data)
    {
        if(!string.Equals(GetAdapterKey(data), "sftp", StringComparison.OrdinalIgnoreCase))
        {
            throw new FormatException("The attachment configuration is not an SFTP configuration.");
        }
        int version = _GetOptionalInt(data, "formatVersion") ?? CURRENT_FORMAT_VERSION;
        if(version != CURRENT_FORMAT_VERSION)
        {
            throw new FormatException($"Unsupported SFTP attachment configuration format version '{version}'.");
        }

        Host = _GetRequiredString(data, "host");
        Port = _GetOptionalInt(data, "port") ?? 22;
        UserName = _GetRequiredString(data, "userName");
        Password = _GetOptionalString(data, "password");
        PrivateKeyPath = _GetOptionalString(data, "privateKeyPath");
        PrivateKeyPassphrase = _GetOptionalString(data, "privateKeyPassphrase");
        HostKeyFingerprint = _GetOptionalString(data, "hostKeyFingerprint");
        ConnectTimeout = _GetTimeSpan(data, "connectTimeout");
        OperationTimeout = _GetTimeSpan(data, "operationTimeout");
        KeepAliveInterval = _GetTimeSpan(data, "keepAliveInterval");
        BufferSize = _GetOptionalUInt(data, "bufferSize");
        EncodingName = _GetOptionalString(data, "encodingName");
        InitialPath = _GetOptionalString(data, "initialPath") ?? ".";
        _Validate();
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // public properties                                                                                                //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Gets or sets the SFTP host.</summary>
    public string Host
    {
        get; set;
    } = string.Empty;


    /// <summary>Gets or sets the SSH port.</summary>
    public int Port
    {
        get; set;
    } = 22;


    /// <summary>Gets or sets the SSH username.</summary>
    public string UserName
    {
        get; set;
    } = string.Empty;


    /// <summary>Gets or sets the optional password.</summary>
    public string? Password
    {
        get; set;
    }


    /// <summary>Gets or sets the optional private-key path.</summary>
    public string? PrivateKeyPath
    {
        get; set;
    }


    /// <summary>Gets or sets the optional private-key passphrase.</summary>
    public string? PrivateKeyPassphrase
    {
        get; set;
    }


    /// <summary>Gets or sets the expected SHA-256 host-key fingerprint.</summary>
    public string? HostKeyFingerprint
    {
        get; set;
    }


    /// <summary>Gets or sets the connection timeout.</summary>
    public TimeSpan? ConnectTimeout
    {
        get; set;
    }


    /// <summary>Gets or sets the timeout for an individual SFTP operation.</summary>
    public TimeSpan? OperationTimeout
    {
        get; set;
    }


    /// <summary>Gets or sets the SSH keep-alive interval.</summary>
    public TimeSpan? KeepAliveInterval
    {
        get; set;
    }


    /// <summary>Gets or sets the maximum SFTP read/write request payload size.</summary>
    public uint? BufferSize
    {
        get; set;
    }


    /// <summary>Gets or sets the optional remote path encoding name.</summary>
    public string? EncodingName
    {
        get; set;
    }


    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // [override] AttachConfig                                                                                          //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <inheritdoc />
    public override string AdapterKey
    {
        get { return "sftp"; }
    }


    /// <inheritdoc />
    public override string InitialPath
    {
        get; set;
    } = ".";


    /// <inheritdoc />
    public override SftpAdapter CreateAdapter()
    {
        _Validate();
        SftpAdapterOptions options = new() { ConnectTimeout = ConnectTimeout,
                                             OperationTimeout = OperationTimeout,
                                             KeepAliveInterval = KeepAliveInterval,
                                             BufferSize = BufferSize,
                                             PrivateKeyPath = PrivateKeyPath,
                                             PrivateKeyPassphrase = PrivateKeyPassphrase,
                                             HostKeyFingerprint = HostKeyFingerprint,
                                             Encoding = EncodingName is null ? new UTF8Encoding(false, true) : Encoding.GetEncoding(EncodingName) };

        return new SftpAdapter(Host, Port, UserName, Password, options);
    }


    /// <inheritdoc />
    public override JsonObject Serialize()
    {
        _Validate();
        return new JsonObject { [ADAPTER_PROPERTY_NAME] = AdapterKey,
                                ["formatVersion"] = CURRENT_FORMAT_VERSION,
                                ["host"] = Host,
                                ["port"] = Port,
                                ["userName"] = UserName,
                                ["password"] = Password,
                                ["privateKeyPath"] = PrivateKeyPath,
                                ["privateKeyPassphrase"] = PrivateKeyPassphrase,
                                ["hostKeyFingerprint"] = HostKeyFingerprint,
                                ["connectTimeout"] = _SerializeTimeSpan(ConnectTimeout),
                                ["operationTimeout"] = _SerializeTimeSpan(OperationTimeout),
                                ["keepAliveInterval"] = _SerializeTimeSpan(KeepAliveInterval),
                                ["bufferSize"] = BufferSize is uint bufferSize ? JsonValue.Create(bufferSize) : null,
                                ["encodingName"] = EncodingName,
                                ["initialPath"] = InitialPath };
    }
}
