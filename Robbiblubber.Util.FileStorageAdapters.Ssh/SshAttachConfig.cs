namespace Robbiblubber.Util.FileStorageAdapters.Ssh;

using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;



/// <summary>This class provides a serializable SSH attachment configuration.</summary>
public sealed class SshAttachConfig: AttachConfig
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // public constants                                                                                                 //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>The current serialized SSH configuration format version.</summary>
    public const int CURRENT_FORMAT_VERSION = 1;



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // constructors                                                                                                     //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Creates a new instance of this class.</summary>
    /// <param name="host">The SSH host.</param>
    /// <param name="userName">The SSH user name.</param>
    public SshAttachConfig(string host, string userName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(host);
        ArgumentException.ThrowIfNullOrWhiteSpace(userName);

        Host = host;
        UserName = userName;
    }


    /// <summary>Creates a new instance of this class.</summary>
    /// <param name="adapter">The SSH adapter.</param>
    public SshAttachConfig(SshAdapter adapter)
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
        EncodingName = adapter._Encoding.WebName;
        InitialPath = adapter._WorkingDirectory;

        _Validate();
    }


    /// <summary>Creates a new instance of this class.</summary>
    /// <param name="data">The JSON object.</param>
    public SshAttachConfig(JsonObject data): base(data)
    {
        if(!string.Equals(GetAdapterKey(data), "ssh", StringComparison.OrdinalIgnoreCase)) { throw new FormatException("The attachment configuration is not an SSH configuration."); }

        int version = _GetOptionalInt(data, "formatVersion") ?? CURRENT_FORMAT_VERSION;
        if(version != CURRENT_FORMAT_VERSION) { throw new FormatException($"Unsupported SSH attachment configuration format version '{version}'."); }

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
        EncodingName = _GetOptionalString(data, "encodingName");
        InitialPath = _GetOptionalString(data, "initialPath") ?? ".";

        _Validate();
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // private static methods                                                                                           //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Gets an optional string property from a JSON object.</summary>
    /// <param name="data">The JSON object.</param>
    /// <param name="name">The name of the property.</param>
    /// <returns>Returns the string value of the property, or null if the property does not exist.</returns>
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
    /// <returns>Returns the integer value of the property, or null if the property does not exist.</returns>
    private static int? _GetOptionalInt(JsonObject data, string name)
    {
        JsonNode? node = data[name];
        if(node is null) { return null; }

        try
        {
            return node.GetValue<int>();
        }
        catch(Exception ex) when(ex is InvalidOperationException or FormatException) { throw new FormatException($"Property '{name}' has an invalid value.", ex); }
    }


    /// <summary>Gets a time span property from a JSON object.</summary>
    /// <param name="data">The JSON object.</param>
    /// <param name="name">The name of the property.</param>
    /// <returns>Returns the time span value of the property, or null if the property does not exist.</returns>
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


    /// <summary>Serializes a time span value to a JSON node.</summary>
    /// <param name="value">The time span value.</param>
    /// <returns>Returns a JSON node representing the time span value, or null if the value is null.</returns>
    private static JsonNode? _SerializeTimeSpan(TimeSpan? value)
    {
        return value is TimeSpan time ? JsonValue.Create(time.ToString("c", CultureInfo.InvariantCulture)) : null;
    }


    /// <summary>Validates a time span value.</summary>
    /// <param name="value">The time span value.</param>
    /// <param name="name">The name of the property.</param>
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
    // public properties                                                                                                //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Gets or sets the SSH host.</summary>
    public string Host
    {
        get; set;
    } = string.Empty;


    /// <summary>Gets or sets the SSH port.</summary>
    public int Port
    {
        get; set;
    } = 22;


    /// <summary>Gets or sets the SSH user name.</summary>
    public string UserName
    {
        get; set;
    } = string.Empty;


    /// <summary>Gets or sets the SSH password.</summary>
    public string? Password
    {
        get; set;
    }


    /// <summary>Gets or sets the path to the SSH private key.</summary>
    public string? PrivateKeyPath
    {
        get; set;
    }


    /// <summary>Gets or sets the passphrase for the SSH private key.</summary>
    public string? PrivateKeyPassphrase
    {
        get; set;
    }


    /// <summary>Gets or sets the SSH host key fingerprint.</summary>
    public string? HostKeyFingerprint
    {
        get; set;
    }


    /// <summary>Gets or sets the connect timeout.</summary>
    public TimeSpan? ConnectTimeout
    {
        get; set;
    }


    /// <summary>Gets or sets the operation timeout.</summary>
    public TimeSpan? OperationTimeout
    {
        get; set;
    }


    /// <summary>Gets or sets the keep-alive interval.</summary>
    public TimeSpan? KeepAliveInterval
    {
        get; set;
    }


    /// <summary>Gets or sets the encoding name.</summary>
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
        get { return "ssh"; }
    }


    /// <inheritdoc />
    public override string InitialPath
    {
        get; set;
    } = ".";


    /// <inheritdoc />
    public override SshAdapter CreateAdapter()
    {
        _Validate();

        SshAdapterOptions options = new() { ConnectTimeout = ConnectTimeout,
                                            OperationTimeout = OperationTimeout,
                                            KeepAliveInterval = KeepAliveInterval,
                                            PrivateKeyPath = PrivateKeyPath,
                                            PrivateKeyPassphrase = PrivateKeyPassphrase,
                                            HostKeyFingerprint = HostKeyFingerprint,
                                            Encoding = EncodingName is null ? new UTF8Encoding(false, true) : Encoding.GetEncoding(EncodingName) };

        return new SshAdapter(Host, Port, UserName, Password, options);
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
                                ["encodingName"] = EncodingName,
                                ["initialPath"] = InitialPath };
    }
}
