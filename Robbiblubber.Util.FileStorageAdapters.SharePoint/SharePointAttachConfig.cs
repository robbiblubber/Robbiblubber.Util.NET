namespace Robbiblubber.Util.FileStorageAdapters.SharePoint;

using System.Text.Json.Nodes;



/// <summary>This class provides a serializable SharePoint attachment configuration.</summary>
public sealed class SharePointAttachConfig: AttachConfig
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // public constants                                                                                                 //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>The current serialized SharePoint configuration format version.</summary>
    public const int CURRENT_FORMAT_VERSION = 1;



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // constructors                                                                                                     //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Creates a new configuration for a SharePoint site URL.</summary>
    /// <param name="siteUrl">The URL of the SharePoint site.</param>
    /// <param name="tenantId">The tenant ID for authentication.</param>
    /// <param name="clientId">The client ID for authentication.</param>
    public SharePointAttachConfig(string siteUrl, string tenantId, string clientId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(siteUrl);
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        ArgumentException.ThrowIfNullOrWhiteSpace(clientId);

        SiteUrl = siteUrl;
        TenantId = tenantId;
        ClientId = clientId;
    }


    /// <summary>Creates a configuration from target, authentication, and optional transfer settings.</summary>
    /// <param name="target">The SharePoint target.</param>
    /// <param name="authentication">The SharePoint authentication options.</param>
    /// <param name="options">The SharePoint adapter options.</param>
    public SharePointAttachConfig(SharePointTarget target, SharePointAuthenticationOptions authentication, SharePointAdapterOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(authentication);

        options ??= new SharePointAdapterOptions();

        DriveId = target.DriveId;
        SiteId = target.SiteId;
        SiteUrl = target.SiteUrl;
        HostName = target.HostName;
        SitePath = target.SitePath;
        LibraryName = target.LibraryName;
        AuthenticationMode = authentication.Mode;
        TenantId = authentication.TenantId;
        ClientId = authentication.ClientId;
        ClientSecret = authentication.ClientSecret;
        RedirectUri = authentication.RedirectUri;
        CertificatePath = authentication.CertificatePath;
        CertificatePassword = authentication.CertificatePassword;
        ManagedIdentityClientId = authentication.ManagedIdentityClientId;
        Scopes = authentication.Scopes.ToArray();
        AuthorityHost = authentication.AuthorityHost;
        SimpleUploadLimit = options.SimpleUploadLimit;
        UploadSliceSize = options.UploadSliceSize;
        MaxUploadRetries = options.MaxUploadRetries;
        GraphBaseUrl = options.GraphBaseUrl;

        _Validate();
    }


    /// <summary>Creates a configuration from an existing SharePoint adapter.</summary>
    /// <param name="adapter">SharePoint adapter.</param>
    public SharePointAttachConfig(SharePointAdapter adapter)
    {
        ArgumentNullException.ThrowIfNull(adapter);
        SharePointAuthenticationOptions authentication = adapter._Authentication ?? throw new NotSupportedException("A SharePoint adapter created from an externally supplied GraphServiceClient or TokenCredential cannot expose a serializable authentication configuration.");
        SharePointTarget target = adapter._Target;
        SharePointAdapterOptions options = adapter._Options;

        DriveId = target.DriveId;
        SiteId = target.SiteId;
        SiteUrl = target.SiteUrl;
        HostName = target.HostName;
        SitePath = target.SitePath;
        LibraryName = target.LibraryName;
        AuthenticationMode = authentication.Mode;
        TenantId = authentication.TenantId;
        ClientId = authentication.ClientId;
        ClientSecret = authentication.ClientSecret;
        RedirectUri = authentication.RedirectUri;
        CertificatePath = authentication.CertificatePath;
        CertificatePassword = authentication.CertificatePassword;
        ManagedIdentityClientId = authentication.ManagedIdentityClientId;
        Scopes = authentication.Scopes.ToArray();
        AuthorityHost = authentication.AuthorityHost;
        SimpleUploadLimit = options.SimpleUploadLimit;
        UploadSliceSize = options.UploadSliceSize;
        MaxUploadRetries = options.MaxUploadRetries;
        GraphBaseUrl = options.GraphBaseUrl;

        _Validate();
    }


    /// <summary>Creates a configuration from its JSON representation.</summary>
    /// <param name="data">The JSON object representing the configuration.</param>
    public SharePointAttachConfig(JsonObject data): base(data)
    {
        if(!string.Equals(GetAdapterKey(data), "sp", StringComparison.OrdinalIgnoreCase))
        {
            throw new FormatException("The attachment configuration is not a SharePoint configuration.");
        }
        int version = _GetOptionalInt(data, "formatVersion") ?? CURRENT_FORMAT_VERSION;
        if(version != CURRENT_FORMAT_VERSION)
        {
            throw new FormatException($"Unsupported SharePoint attachment configuration format version '{version}'.");
        }

        DriveId = _GetOptionalString(data, "driveId");
        SiteId = _GetOptionalString(data, "siteId");
        SiteUrl = _GetOptionalString(data, "siteUrl");
        HostName = _GetOptionalString(data, "hostName");
        SitePath = _GetOptionalString(data, "sitePath");
        LibraryName = _GetOptionalString(data, "libraryName");
        AuthenticationMode = _GetEnum(data, "authenticationMode", SharePointAuthenticationMode.INTERACTIVE_BROWSER);
        TenantId = _GetOptionalString(data, "tenantId");
        ClientId = _GetOptionalString(data, "clientId");
        ClientSecret = _GetOptionalString(data, "clientSecret");
        RedirectUri = _GetOptionalString(data, "redirectUri") ?? "http://localhost";
        CertificatePath = _GetOptionalString(data, "certificatePath");
        CertificatePassword = _GetOptionalString(data, "certificatePassword");
        ManagedIdentityClientId = _GetOptionalString(data, "managedIdentityClientId");
        Scopes = _GetScopes(data);
        AuthorityHost = _GetOptionalString(data, "authorityHost");
        InitialPath = _GetOptionalString(data, "initialPath") ?? "/";
        SimpleUploadLimit = _GetOptionalLong(data, "simpleUploadLimit") ?? SharePointAdapterOptions.DEFAULT_SIMPLE_UPLOAD_LIMIT;
        UploadSliceSize = _GetOptionalInt(data, "uploadSliceSize") ?? SharePointAdapterOptions.DEFAULT_UPLOAD_SLICE_SIZE;
        MaxUploadRetries = _GetOptionalInt(data, "maxUploadRetries") ?? 3;
        GraphBaseUrl = _GetOptionalString(data, "graphBaseUrl");

        _Validate();
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // private static methods                                                                                           //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Gets an optional string property from a JSON object.</summary>
    /// <param name="data">The JSON object.</param>
    /// <param name="name">The property name.</param>
    /// <returns>The property value, or <c>null</c> if the property is not present.</returns>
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


    /// <summary>Gets an optional integer property from a JSON object.</summary>
    /// <param name="data">The JSON object.</param>
    /// <param name="name">The property name.</param>
    /// <returns>The property value, or <c>null</c> if the property is not present.</returns>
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


    /// <summary>Gets an optional long property from a JSON object.</summary>
    /// <param name="data">The JSON object.</param>
    /// <param name="name">The property name.</param>
    /// <returns>The property value, or <c>null</c> if the property is not present.</returns>
    private static long? _GetOptionalLong(JsonObject data, string name)
    {
        JsonNode? node = data[name];
        if(node is null) { return null; }
        try
        {
            return node.GetValue<long>();
        }
        catch(Exception ex) when(ex is InvalidOperationException or FormatException or OverflowException) { throw new FormatException($"Property '{name}' has an invalid value.", ex); }
    }


    /// <summary>Gets an enum property from a JSON object.</summary>
    /// <param name="data">The JSON object.</param>
    /// <param name="name">The property name.</param>
    /// <param name="defaultValue">The default value to return if the property is not present.</param>
    /// <typeparam name="T">The enum type.</typeparam>
    /// <returns>The property value, or the default value if the property is not present.</returns>
    private static T _GetEnum<T>(JsonObject data, string name, T defaultValue) where T: struct, Enum
    {
        string? value = _GetOptionalString(data, name);
        if(value is null) { return defaultValue; }

        if(!Enum.TryParse(value, true, out T result) || !Enum.IsDefined(typeof(T), result)) { throw new FormatException($"Property '{name}' contains unsupported value '{value}'."); }

        return result;
    }


    /// <summary>Gets the scopes property from a JSON object.</summary>
    /// <param name="data">The JSON object.</param>
    /// <returns>The scopes property value, or the default scope if the property is not present.</returns>
    private static string[] _GetScopes(JsonObject data)
    {
        JsonNode? node = data["scopes"];
        if(node is null) { return new[] { SharePointAuthenticationOptions.DEFAULT_SCOPE }; }
        if(node is not JsonArray array) { throw new FormatException("Property 'scopes' must be an array."); }

        try
        {
            string[] scopes = array.Select(i => i?.GetValue<string>() ?? string.Empty).Where(i => !string.IsNullOrWhiteSpace(i)).ToArray();
            if(scopes.Length == 0) { throw new FormatException("Property 'scopes' must contain at least one scope."); }

            return scopes;
        }
        catch(Exception ex) when(ex is InvalidOperationException or FormatException) { throw new FormatException("Property 'scopes' contains an invalid value.", ex); }
    }


    /// <summary>Serializes the scopes property to a JSON array.</summary>
    /// <param name="scopes">The scopes to serialize.</param>
    /// <returns>A JSON array representing the scopes.</returns>
    private static JsonArray _SerializeScopes(IReadOnlyList<string> scopes)
    {
        JsonArray result = new();
        foreach(string i in scopes) { result.Add(i); }

        return result;
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // private methods                                                                                                  //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Validates the configuration properties.</summary>
    private void _Validate()
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(InitialPath);

        SharePointTarget target = _CreateTarget();
        _ = target;

        if(!Enum.IsDefined(typeof(SharePointAuthenticationMode), AuthenticationMode))
        {
            throw new ArgumentOutOfRangeException(nameof(AuthenticationMode));
        }

        bool requiresApp = AuthenticationMode is SharePointAuthenticationMode.INTERACTIVE_BROWSER or
                                                 SharePointAuthenticationMode.DEVICE_CODE or
                                                 SharePointAuthenticationMode.CLIENT_SECRET or
                                                 SharePointAuthenticationMode.CLIENT_CERTIFICATE;
        if(requiresApp)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(TenantId);
            ArgumentException.ThrowIfNullOrWhiteSpace(ClientId);
        }
        if(AuthenticationMode == SharePointAuthenticationMode.INTERACTIVE_BROWSER)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(RedirectUri);
        }
        if(AuthenticationMode == SharePointAuthenticationMode.CLIENT_SECRET)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(ClientSecret);
        }
        if(AuthenticationMode == SharePointAuthenticationMode.CLIENT_CERTIFICATE)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(CertificatePath);
        }
        if(Scopes.Count == 0 || Scopes.Any(string.IsNullOrWhiteSpace))
        {
            throw new ArgumentException("At least one non-empty Microsoft Graph scope is required.", nameof(Scopes));
        }

        if(SimpleUploadLimit < 0 || SimpleUploadLimit > SharePointAdapterOptions.DEFAULT_SIMPLE_UPLOAD_LIMIT)
        {
            throw new ArgumentOutOfRangeException(nameof(SimpleUploadLimit));
        }
        if(UploadSliceSize <= 0 || UploadSliceSize % (320 * 1024) != 0 || UploadSliceSize >= 60 * 1024 * 1024)
        {
            throw new ArgumentOutOfRangeException(nameof(UploadSliceSize));
        }
        if(MaxUploadRetries < 0) { throw new ArgumentOutOfRangeException(nameof(MaxUploadRetries)); }
    }


    /// <summary>Creates a SharePoint target from the configuration properties.</summary>
    /// <returns>A SharePointTarget representing the configuration properties.</returns>
    private SharePointTarget _CreateTarget()
    {
        bool drive = !string.IsNullOrWhiteSpace(DriveId);
        bool siteId = !string.IsNullOrWhiteSpace(SiteId);
        bool siteUrl = !string.IsNullOrWhiteSpace(SiteUrl);
        bool sitePath = !string.IsNullOrWhiteSpace(HostName) || !string.IsNullOrWhiteSpace(SitePath);
        int forms = (drive ? 1 : 0) + (siteId ? 1 : 0) + (siteUrl ? 1 : 0) + (sitePath ? 1 : 0);
        if(forms != 1)
        {
            throw new ArgumentException("Specify exactly one SharePoint target: DriveId, SiteId, SiteUrl, or HostName plus SitePath.");
        }
        if(sitePath && (string.IsNullOrWhiteSpace(HostName) || string.IsNullOrWhiteSpace(SitePath)))
        {
            throw new ArgumentException("HostName and SitePath must be specified together.");
        }
        if(drive && !string.IsNullOrWhiteSpace(LibraryName))
        {
            throw new ArgumentException("LibraryName cannot be combined with DriveId.");
        }

        return new SharePointTarget
        {
            DriveId = DriveId,
            SiteId = SiteId,
            SiteUrl = SiteUrl,
            HostName = HostName,
            SitePath = SitePath,
            LibraryName = LibraryName
        };
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // public properties                                                                                                //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Gets or sets a direct Microsoft Graph drive ID.</summary>
    public string? DriveId
    {
        get; set;
    }


    /// <summary>Gets or sets a Microsoft Graph site ID.</summary>
    public string? SiteId
    {
        get; set;
    }


    /// <summary>Gets or sets an absolute SharePoint site URL.</summary>
    public string? SiteUrl
    {
        get; set;
    }


    /// <summary>Gets or sets a SharePoint host name.</summary>
    public string? HostName
    {
        get; set;
    }


    /// <summary>Gets or sets a server-relative SharePoint site path.</summary>
    public string? SitePath
    {
        get; set;
    }


    /// <summary>Gets or sets the optional document-library name.</summary>
    public string? LibraryName
    {
        get; set;
    }


    /// <summary>Gets or sets the authentication flow.</summary>
    public SharePointAuthenticationMode AuthenticationMode
    {
        get; set;
    } = SharePointAuthenticationMode.INTERACTIVE_BROWSER;


    /// <summary>Gets or sets the Microsoft Entra tenant ID or tenant name.</summary>
    public string? TenantId
    {
        get; set;
    }


    /// <summary>Gets or sets the application client ID.</summary>
    public string? ClientId
    {
        get; set;
    }


    /// <summary>Gets or sets the application client secret.</summary>
    public string? ClientSecret
    {
        get; set;
    }


    /// <summary>Gets or sets the interactive-browser redirect URI.</summary>
    public string? RedirectUri
    {
        get; set;
    } = "http://localhost";


    /// <summary>Gets or sets the PKCS#12/PFX client-certificate path.</summary>
    public string? CertificatePath
    {
        get; set;
    }


    /// <summary>Gets or sets the client-certificate password.</summary>
    public string? CertificatePassword
    {
        get; set;
    }


    /// <summary>Gets or sets a user-assigned managed-identity client ID.</summary>
    public string? ManagedIdentityClientId
    {
        get; set;
    }


    /// <summary>Gets or sets the Microsoft Graph scopes.</summary>
    public IReadOnlyList<string> Scopes
    {
        get; set;
    } = new[] { SharePointAuthenticationOptions.DEFAULT_SCOPE };


    /// <summary>Gets or sets the Microsoft Entra authority host.</summary>
    public string? AuthorityHost
    {
        get; set;
    }


    /// <summary>Gets or sets the maximum size of a simple upload.</summary>
    public long SimpleUploadLimit
    {
        get; set;
    } = SharePointAdapterOptions.DEFAULT_SIMPLE_UPLOAD_LIMIT;


    /// <summary>Gets or sets the fragment size used for upload sessions.</summary>
    public int UploadSliceSize
    {
        get; set;
    } = SharePointAdapterOptions.DEFAULT_UPLOAD_SLICE_SIZE;


    /// <summary>Gets or sets how often transient upload-fragment failures are retried.</summary>
    public int MaxUploadRetries
    {
        get; set;
    } = 3;


    /// <summary>Gets or sets the Microsoft Graph service root URL.</summary>
    public string? GraphBaseUrl
    {
        get; set;
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // [override] AttachConfig                                                                                          //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <inheritdoc />
    public override string AdapterKey
    {
        get { return "sp"; }
    }


    /// <inheritdoc />
    public override string InitialPath
    {
        get; set;
    } = "/";


    /// <inheritdoc />
    public override SharePointAdapter CreateAdapter()
    {
        _Validate();
        SharePointAuthenticationOptions authentication = new()
        {
            Mode = AuthenticationMode,
            TenantId = TenantId,
            ClientId = ClientId,
            ClientSecret = ClientSecret,
            RedirectUri = RedirectUri,
            CertificatePath = CertificatePath,
            CertificatePassword = CertificatePassword,
            ManagedIdentityClientId = ManagedIdentityClientId,
            Scopes = Scopes.ToArray(),
            AuthorityHost = AuthorityHost
        };

        SharePointAdapterOptions options = new()
        {
            SimpleUploadLimit = SimpleUploadLimit,
            UploadSliceSize = UploadSliceSize,
            MaxUploadRetries = MaxUploadRetries,
            GraphBaseUrl = GraphBaseUrl
        };

        return new SharePointAdapter(_CreateTarget(), authentication, options);
    }


    /// <inheritdoc />
    public override JsonObject Serialize()
    {
        _Validate();

        return new JsonObject
        {
            [ADAPTER_PROPERTY_NAME] = AdapterKey,
            ["formatVersion"] = CURRENT_FORMAT_VERSION,
            ["driveId"] = DriveId,
            ["siteId"] = SiteId,
            ["siteUrl"] = SiteUrl,
            ["hostName"] = HostName,
            ["sitePath"] = SitePath,
            ["libraryName"] = LibraryName,
            ["authenticationMode"] = AuthenticationMode.ToString(),
            ["tenantId"] = TenantId,
            ["clientId"] = ClientId,
            ["clientSecret"] = ClientSecret,
            ["redirectUri"] = RedirectUri,
            ["certificatePath"] = CertificatePath,
            ["certificatePassword"] = CertificatePassword,
            ["managedIdentityClientId"] = ManagedIdentityClientId,
            ["scopes"] = _SerializeScopes(Scopes),
            ["authorityHost"] = AuthorityHost,
            ["initialPath"] = InitialPath,
            ["simpleUploadLimit"] = SimpleUploadLimit,
            ["uploadSliceSize"] = UploadSliceSize,
            ["maxUploadRetries"] = MaxUploadRetries,
            ["graphBaseUrl"] = GraphBaseUrl
        };
    }
}

