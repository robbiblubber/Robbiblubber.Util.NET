namespace Robbiblubber.Util.FileStorageAdapters.SharePoint;

using Robbiblubber.Util.FileStorageAdapters.Internal;

using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography.X509Certificates;

using Azure.Core;
using Azure.Identity;

using Microsoft.Graph;
using Microsoft.Graph.Models;
using Microsoft.Graph.Models.ODataErrors;

using DriveUpload = Microsoft.Graph.Drives.Item.Items.Item.CreateUploadSession;



/// <summary>This class provides a Microsoft Graph based adapter for a SharePoint document library.</summary>
public sealed class SharePointAdapter: IAdapter, IDisposable, IAsyncDisposable
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // private members                                                                                                  //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>The initialized Microsoft Graph client.</summary>
    private readonly GraphServiceClient _Graph;

    /// <summary>The HTTP client used for large-file uploads.</summary>
    private readonly HttpClient _UploadClient = new();

    /// <summary>Whether the adapter owns the Microsoft Graph client.</summary>
    private readonly bool _OwnsGraph;

    /// <summary>Whether the adapter owns the credential resource.</summary>
    private readonly IDisposable? _OwnedCredential;

    /// <summary>The site or drive exposed by the adapter.</summary>
    private readonly SharePointTarget _TargetBuffer;

    /// <summary>The authentication settings used to create the adapter.</summary>
    private readonly SharePointAuthenticationOptions? _AuthenticationBuffer;

    /// <summary>The transfer and endpoint settings used by the adapter.</summary>
    private readonly SharePointAdapterOptions _OptionsBuffer;

    /// <summary>The Graph drive ID of the selected document library.</summary>
    private readonly string _DriveId;

    /// <summary>The Graph site ID, when the target was resolved through a site.</summary>
    private readonly string? _SiteId;

    /// <summary>The selected document-library name.</summary>
    private readonly string? _LibraryName;

    /// <summary>The web URL of the selected document library, when returned by Graph.</summary>
    private readonly string? _WebUrl;

    /// <summary>The SharePoint element info for the document-library root.</summary>
    private readonly _SharePointElementInfo _RootInfo;

    /// <summary>Coordinates active operations with resource disposal.</summary>
    private readonly _ConcurrentAdapterLifetime _Lifetime = new();



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // constructors                                                                                                     //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Creates new instance of this class.</summary>
    /// <param name="graph">The initialized Microsoft Graph client.</param>
    /// <param name="target">The site or drive exposed by the adapter.</param>
    /// <param name="options">Optional transfer and endpoint settings.</param>
    /// <param name="ownsGraph">Whether the adapter disposes the supplied client.</param>
    public SharePointAdapter(GraphServiceClient graph, SharePointTarget target, SharePointAdapterOptions? options = null, bool ownsGraph = false): this(graph, target, options, ownsGraph, null, null)
    {}


    /// <summary>Creates new instance of this class.</summary>
    /// <param name="graph">The initialized Microsoft Graph client.</param>
    /// <param name="driveId">The ID of the Microsoft Graph drive to expose.</param>
    /// <param name="options">Optional transfer and endpoint settings.</param>
    /// <param name="ownsGraph">Whether the adapter disposes the supplied client.</param>
    public SharePointAdapter(GraphServiceClient graph, string driveId, SharePointAdapterOptions? options = null, bool ownsGraph = false): this(graph, SharePointTarget.FromDriveId(driveId), options, ownsGraph)
    {}


    /// <summary>Creates new instance of this class.</summary>
    /// <param name="credential">The Azure Core token credential to use for authentication.</param>
    /// <param name="target">The SharePoint site or drive to expose.</param>
    /// <param name="scopes">The scopes to request during authentication.</param>
    /// <param name="options">Additional options for the SharePoint adapter.</param>
    /// <param name="ownsCredential">Whether the adapter disposes the supplied credential.</param>
    /// <remarks>This is the universal initialization path for credentials not modeled explicitly by this package, including
    ///          authorization-code, on-behalf-of, workload-identity, Azure CLI, developer CLI, environment and custom credentials.</remarks>
    public SharePointAdapter(TokenCredential credential, SharePointTarget target, IReadOnlyList<string>? scopes = null, SharePointAdapterOptions? options = null, bool ownsCredential = false): this(_CreateResources(credential, scopes, options, ownsCredential ? credential as IDisposable : null), target, null, options)
    {}


    /// <summary>Creates new instance of this class.</summary>
    /// <param name="target">The SharePoint site or drive to expose.</param>
    /// <param name="authentication">The authentication settings to use.</param>
    /// <param name="options">Additional options for the SharePoint adapter.</param>
    public SharePointAdapter(SharePointTarget target, SharePointAuthenticationOptions authentication, SharePointAdapterOptions? options = null): this(_CreateResources(authentication, options), target, authentication, options)
    {}


    /// <summary>Creates new instance of this class.</summary>
    /// <param name="resources">The resources used to initialize the adapter.</param>
    /// <param name="target">The SharePoint site or drive to expose.</param>
    /// <param name="authentication">The authentication settings to use.</param>
    /// <param name="options">Additional options for the SharePoint adapter.</param>
    private SharePointAdapter((GraphServiceClient Graph, IDisposable? Credential) resources, SharePointTarget target, SharePointAuthenticationOptions? authentication, SharePointAdapterOptions? options): this(resources.Graph, target, options, true, resources.Credential, authentication)
    {}


    /// <summary>Creates new instance of this class.</summary>
    /// <param name="graph">The Microsoft Graph client to use for authentication and requests.</param>
    /// <param name="target">The SharePoint site or drive to expose.</param>
    /// <param name="options">Additional options for the SharePoint adapter.</param>
    /// <param name="ownsGraph">Whether the adapter disposes the supplied client.</param>
    /// <param name="ownedCredential">The credential owned by the adapter, if any.</param>
    /// <param name="authentication">The authentication settings to use.</param>
    private SharePointAdapter(GraphServiceClient graph, SharePointTarget target, SharePointAdapterOptions? options, bool ownsGraph, IDisposable? ownedCredential, SharePointAuthenticationOptions? authentication)
    {
        _Graph = graph;
        _OwnsGraph = ownsGraph;
        _OwnedCredential = ownedCredential;

        try
        {
            ArgumentNullException.ThrowIfNull(graph);
            ArgumentNullException.ThrowIfNull(target);

            _ValidateTarget(target);
            _OptionsBuffer = _Clone(options ?? new SharePointAdapterOptions());
            _ValidateOptions(_OptionsBuffer);
            _TargetBuffer = _Clone(target);
            _AuthenticationBuffer = authentication is null ? null : _Clone(authentication);

            if(!string.IsNullOrWhiteSpace(_OptionsBuffer.GraphBaseUrl))
            {
                string requestedBaseUrl = _OptionsBuffer.GraphBaseUrl.TrimEnd('/');
                if(!string.Equals(_Graph.RequestAdapter.BaseUrl!.TrimEnd('/'), requestedBaseUrl, StringComparison.Ordinal))
                {
                    throw new ArgumentException("Configure GraphBaseUrl on the Graph client before constructing the adapter.", nameof(options));
                }
            }

            (string driveId, string? siteId, string? libraryName, string? webUrl) = _ResolveTargetAsync(CancellationToken.None).GetAwaiter().GetResult();
            _DriveId = driveId;
            _SiteId = siteId;
            _LibraryName = libraryName;
            _WebUrl = webUrl;
            _RootInfo = _GetRootInfoAsync(CancellationToken.None).GetAwaiter().GetResult();
        }
        catch(Exception ex)
        {
            try { _DisposeResources(); }
            catch(AggregateException cleanup)
            {
                throw new AggregateException("SharePoint initialization and resource disposal failed.", new[] { ex }.Concat(cleanup.InnerExceptions));
            }
            throw;
        }
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // public static methods                                                                                            //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Opens a SharePoint directory using an existing Microsoft Graph client.</summary>
    /// <param name="graph">The Microsoft Graph client to use for authentication and requests.</param>
    /// <param name="target">The SharePoint site or drive to expose.</param>
    /// <param name="path">The path of the directory to open.</param>
    /// <param name="options">Additional options for the SharePoint adapter.</param>
    /// <returns>The opened directory.</returns>
    public static IDirectory Open(GraphServiceClient graph, SharePointTarget target, string path = ".", SharePointAdapterOptions? options = null)
    {
        return new SharePointAdapter(graph, target, options).OpenDirectory(path);
    }


    /// <summary>Opens a SharePoint directory using any Azure Core token credential.</summary>
    /// <param name="credential">The Azure Core token credential to use for authentication.</param>
    /// <param name="target">The SharePoint site or drive to expose.</param>
    /// <param name="path">The path of the directory to open.</param>
    /// <param name="scopes">The scopes to request during authentication.</param>
    /// <param name="options">Additional options for the SharePoint adapter.</param>
    /// <returns>The opened directory.</returns>
    public static IDirectory Open(TokenCredential credential, SharePointTarget target, string path = ".", IReadOnlyList<string>? scopes = null, SharePointAdapterOptions? options = null)
    {
        return new SharePointAdapter(credential, target, scopes, options).OpenDirectory(path);
    }


    /// <summary>Opens a SharePoint directory using serializable authentication settings.</summary>
    /// <param name="target">The SharePoint site or drive to expose.</param>
    /// <param name="authentication">The authentication settings to use.</param>
    /// <param name="path">The path of the directory to open.</param>
    /// <param name="options">Additional options for the SharePoint adapter.</param>
    /// <returns>The opened directory.</returns>
    public static IDirectory Open(SharePointTarget target, SharePointAuthenticationOptions authentication, string path = ".", SharePointAdapterOptions? options = null)
    {
        return new SharePointAdapter(target, authentication, options).OpenDirectory(path);
    }


    /// <summary>Creates an adapter that authenticates a user in the system browser.</summary>
    /// <param name="target">The SharePoint site or drive to expose.</param>
    /// <param name="tenantId">The tenant ID of the Azure AD application.</param>
    /// <param name="clientId">The client ID of the Azure AD application.</param>
    /// <param name="redirectUri">The redirect URI for the authentication response.</param>
    /// <param name="scopes">The scopes to request during authentication.</param>
    /// <param name="options">Additional options for the SharePoint adapter.</param>
    /// <returns>The initialized SharePoint adapter.</returns>
    public static SharePointAdapter CreateInteractive(SharePointTarget target, string tenantId, string clientId, string redirectUri = "http://localhost", IReadOnlyList<string>? scopes = null, SharePointAdapterOptions? options = null)
    {
        return new SharePointAdapter(target, new SharePointAuthenticationOptions() { Mode = SharePointAuthenticationMode.INTERACTIVE_BROWSER,
                                                                                     TenantId = tenantId,
                                                                                     ClientId = clientId,
                                                                                     RedirectUri = redirectUri,
                                                                                     Scopes = scopes ?? new[] { SharePointAuthenticationOptions.DEFAULT_SCOPE } }, options);
    }


    /// <summary>Creates an adapter that authenticates a user with a device code.</summary>
    /// <param name="target">The SharePoint site or drive to expose.</param>
    /// <param name="tenantId">The tenant ID of the Azure AD application.</param>
    /// <param name="clientId">The client ID of the Azure AD application.</param>
    /// <param name="callback">A callback function to handle the device code information.</param>
    /// <param name="scopes">The scopes to request during authentication.</param>
    /// <param name="options">Additional options for the SharePoint adapter.</param>
    /// <returns>The initialized SharePoint adapter.</returns>
    public static SharePointAdapter CreateDeviceCode(SharePointTarget target, string tenantId, string clientId, Func<DeviceCodeInfo, CancellationToken, Task>? callback = null, IReadOnlyList<string>? scopes = null, SharePointAdapterOptions? options = null)
    {
        return new SharePointAdapter(target, new SharePointAuthenticationOptions() { Mode = SharePointAuthenticationMode.DEVICE_CODE,
                                                                                     TenantId = tenantId,
                                                                                     ClientId = clientId,
                                                                                     Scopes = scopes ?? new[] { SharePointAuthenticationOptions.DEFAULT_SCOPE },
                                                                                     DeviceCodeCallback = callback }, options);
    }


    /// <summary>Creates an adapter that authenticates an application with a client secret.</summary>
    /// <param name="target">The SharePoint site or drive to expose.</param>
    /// <param name="tenantId">The tenant ID of the Azure AD application.</param>
    /// <param name="clientId">The client ID of the Azure AD application.</param>
    /// <param name="clientSecret">The client secret of the Azure AD application.</param>
    /// <param name="scopes">The scopes to request during authentication.</param>
    /// <param name="options">Additional options for the SharePoint adapter.</param>
    /// <returns>The initialized SharePoint adapter.</returns>
    public static SharePointAdapter CreateClientSecret(SharePointTarget target, string tenantId, string clientId, string clientSecret, IReadOnlyList<string>? scopes = null, SharePointAdapterOptions? options = null)
    {
        return new SharePointAdapter(target, new SharePointAuthenticationOptions() { Mode = SharePointAuthenticationMode.CLIENT_SECRET,
                                                                                     TenantId = tenantId,
                                                                                     ClientId = clientId,
                                                                                     ClientSecret = clientSecret,
                                                                                     Scopes = scopes ?? new[] { SharePointAuthenticationOptions.DEFAULT_SCOPE } }, options);
    }


    /// <summary>Creates an adapter that authenticates an application with a PKCS#12/PFX certificate.</summary>
    /// <param name="target">The SharePoint site or drive to expose.</param>
    /// <param name="tenantId">The tenant ID of the Azure AD application.</param>
    /// <param name="clientId">The client ID of the Azure AD application.</param>
    /// <param name="certificatePath">The path to the PKCS#12/PFX certificate file.</param>
    /// <param name="certificatePassword">The password for the certificate, if any.</param>
    /// <param name="scopes">The scopes to request during authentication.</param>
    /// <param name="options">Additional options for the SharePoint adapter.</param>
    /// <returns>The initialized SharePoint adapter.</returns>
    public static SharePointAdapter CreateClientCertificate(SharePointTarget target, string tenantId, string clientId, string certificatePath, string? certificatePassword = null, IReadOnlyList<string>? scopes = null, SharePointAdapterOptions? options = null)
    {
        return new SharePointAdapter(target, new SharePointAuthenticationOptions() { Mode = SharePointAuthenticationMode.CLIENT_CERTIFICATE,
                                                                                     TenantId = tenantId,
                                                                                     ClientId = clientId,
                                                                                     CertificatePath = certificatePath,
                                                                                     CertificatePassword = certificatePassword,
                                                                                     Scopes = scopes ?? new[] { SharePointAuthenticationOptions.DEFAULT_SCOPE } }, options);
    }


    /// <summary>Creates an adapter that authenticates with an Azure managed identity.</summary>
    /// <param name="target">The SharePoint site or drive to expose.</param>
    /// <param name="managedIdentityClientId">The client ID of the managed identity to use.</param>
    /// <param name="scopes">The scopes to request during authentication.</param>
    /// <param name="options">Additional options for the SharePoint adapter.</param>
    /// <returns>The initialized SharePoint adapter.</returns>
    public static SharePointAdapter CreateManagedIdentity(SharePointTarget target, string? managedIdentityClientId = null, IReadOnlyList<string>? scopes = null, SharePointAdapterOptions? options = null)
    {
        return new SharePointAdapter(target, new SharePointAuthenticationOptions() { Mode = SharePointAuthenticationMode.MANAGED_IDENTITY,
                                                                                     ManagedIdentityClientId = managedIdentityClientId,
                                                                                     Scopes = scopes ?? new[] { SharePointAuthenticationOptions.DEFAULT_SCOPE } }, options);
    }


    /// <summary>Creates an adapter using the Azure Identity default credential chain.</summary>
    /// <param name="target">The SharePoint site or drive to expose.</param>
    /// <param name="managedIdentityClientId">The client ID of the managed identity to use.</param>
    /// <param name="scopes">The scopes to request during authentication.</param>
    /// <param name="options">Additional options for the SharePoint adapter.</param>
    /// <returns>The initialized SharePoint adapter.</returns>
    public static SharePointAdapter CreateDefaultCredential(SharePointTarget target, string? managedIdentityClientId = null, IReadOnlyList<string>? scopes = null, SharePointAdapterOptions? options = null)
    {
        return new SharePointAdapter(target, new SharePointAuthenticationOptions() { Mode = SharePointAuthenticationMode.DEFAULT_AZURE_CREDENTIALS,
                                                                                     ManagedIdentityClientId = managedIdentityClientId,
                                                                                     Scopes = scopes ?? new[] { SharePointAuthenticationOptions.DEFAULT_SCOPE } }, options);
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // internal static methods                                                                                          //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Normalizes a SharePoint path relative to a base path.</summary>
    /// <param name="basePath">The base path.</param>
    /// <param name="path">The path to normalize.</param>
    /// <returns>The normalized path.</returns>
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


    /// <summary>Gets the parent path of a SharePoint path.</summary>
    /// <param name="path">The SharePoint path.</param>
    /// <returns>The parent path.</returns>
    internal static string _GetParentPath(string path)
    {
        string normalized = _NormalizePath("/", path);
        if(normalized == "/") { return "/"; }
        int separator = normalized.LastIndexOf('/');
        return separator <= 0 ? "/" : normalized[..separator];
    }


    /// <summary>Gets the name of a SharePoint path.</summary>
    /// <param name="path">The SharePoint path.</param>
    /// <returns>The name of the path.</returns>
    internal static string _GetName(string path)
    {
        string normalized = _NormalizePath("/", path);
        if(normalized == "/") { return "/"; }
        return normalized[(normalized.LastIndexOf('/') + 1)..];
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // private static methods                                                                                           //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Creates a Microsoft Graph client using a token credential.</summary>
    /// <param name="credential">The token credential.</param>
    /// <param name="scopes">The scopes for the token credential.</param>
    /// <param name="options">The SharePoint adapter options.</param>
    /// <returns>The Microsoft Graph client.</returns>
    private static GraphServiceClient _CreateGraphClient(TokenCredential credential, IReadOnlyList<string>? scopes, SharePointAdapterOptions? options)
    {
        ArgumentNullException.ThrowIfNull(credential);
        string[] effectiveScopes = _ValidateScopes(scopes ?? new[] { SharePointAuthenticationOptions.DEFAULT_SCOPE });
        GraphServiceClient graph = new(credential, effectiveScopes);

        try
        {
            if(!string.IsNullOrWhiteSpace(options?.GraphBaseUrl)) { graph.RequestAdapter.BaseUrl = options.GraphBaseUrl.TrimEnd('/'); }
            return graph;
        }
        catch(Exception ex)
        {
            try { _DisposeGraph(graph); }
            catch(Exception cleanup) { throw new AggregateException("Graph client initialization and disposal failed.", ex, cleanup); }
            throw;
        }
    }


    /// <summary>Creates the necessary resources for the SharePoint adapter.</summary>
    /// <param name="authentication">The authentication settings.</param>
    /// <param name="options">The SharePoint adapter options.</param>
    /// <returns>A tuple containing the Microsoft Graph client and the owned credential resource.</returns>
    private static (GraphServiceClient Graph, IDisposable? Credential) _CreateResources(SharePointAuthenticationOptions authentication, SharePointAdapterOptions? options)
    {
        ArgumentNullException.ThrowIfNull(authentication);
        _ValidateAuthentication(authentication);

        TokenCredential credential = _CreateCredential(authentication, out IDisposable? ownedResource);
        return _CreateResources(credential, authentication.Scopes, options, ownedResource);
    }


    /// <summary>Creates a Graph client and transfers ownership of the supplied authentication resource on success.</summary>
    /// <param name="credential">The token credential.</param>
    /// <param name="scopes">The scopes for the token credential.</param>
    /// <param name="options">The SharePoint adapter options.</param>
    /// <param name="ownedResource">The authentication resource to dispose if initialization fails, or null for caller-owned resources.</param>
    /// <returns>The Graph client and its owned authentication resource.</returns>
    private static (GraphServiceClient Graph, IDisposable? Credential) _CreateResources(TokenCredential credential, IReadOnlyList<string>? scopes, SharePointAdapterOptions? options, IDisposable? ownedResource)
    {
        try
        {
            GraphServiceClient graph = _CreateGraphClient(credential, scopes, options);
            return (graph, ownedResource);
        }
        catch(Exception ex)
        {
            try { ownedResource?.Dispose(); }
            catch(Exception cleanup) { throw new AggregateException("Graph client creation and authentication resource disposal failed.", ex, cleanup); }
            throw;
        }
    }


    /// <summary>Creates a token credential based on the authentication settings.</summary>
    /// <param name="options">The authentication options.</param>
    /// <param name="ownedResource">The owned credential resource.</param>
    /// <returns>The token credential.</returns>
    private static TokenCredential _CreateCredential(SharePointAuthenticationOptions options, out IDisposable? ownedResource)
    {
        Uri? authorityHost = string.IsNullOrWhiteSpace(options.AuthorityHost) ? null : new Uri(options.AuthorityHost, UriKind.Absolute);
        ownedResource = null;

        switch(options.Mode)
        {
            case SharePointAuthenticationMode.INTERACTIVE_BROWSER:
                InteractiveBrowserCredentialOptions interactive = new()
                {
                    TenantId = options.TenantId,
                    ClientId = options.ClientId,
                    RedirectUri = new Uri(options.RedirectUri!, UriKind.Absolute)
                };
                if(authorityHost is not null) { interactive.AuthorityHost = authorityHost; }
                TokenCredential interactiveCredential = new InteractiveBrowserCredential(interactive);
                ownedResource = interactiveCredential as IDisposable;

                return interactiveCredential;

            case SharePointAuthenticationMode.DEVICE_CODE:
                DeviceCodeCredentialOptions device = new()
                {
                    TenantId = options.TenantId,
                    ClientId = options.ClientId,
                    DeviceCodeCallback = options.DeviceCodeCallback ?? ((message, _) =>
                    {
                        Console.WriteLine(message.Message);
                        return Task.CompletedTask;
                    })
                };
                if(authorityHost is not null) { device.AuthorityHost = authorityHost; }
                TokenCredential deviceCredential = new DeviceCodeCredential(device);
                ownedResource = deviceCredential as IDisposable;

                return deviceCredential;

            case SharePointAuthenticationMode.CLIENT_SECRET:
                ClientSecretCredentialOptions secret = new();
                if(authorityHost is not null) { secret.AuthorityHost = authorityHost; }
                TokenCredential secretCredential = new ClientSecretCredential(options.TenantId!, options.ClientId!, options.ClientSecret!, secret);
                ownedResource = secretCredential as IDisposable;

                return secretCredential;

            case SharePointAuthenticationMode.CLIENT_CERTIFICATE:
                #if NET9_0_OR_GREATER
                X509Certificate2 certificate = X509CertificateLoader.LoadPkcs12FromFile(
                    options.CertificatePath!,
                    options.CertificatePassword,
                    X509KeyStorageFlags.EphemeralKeySet);
                #else
                X509Certificate2 certificate = new(options.CertificatePath!,
                                                    options.CertificatePassword,
                                                    X509KeyStorageFlags.EphemeralKeySet);
                #endif

                TokenCredential? certificateCredential = null;
                try
                {
                    ClientCertificateCredentialOptions certificateOptions = new();
                    if(authorityHost is not null) { certificateOptions.AuthorityHost = authorityHost; }
                    certificateCredential = new ClientCertificateCredential(options.TenantId!, options.ClientId!, certificate, certificateOptions);
                    ownedResource = new _OwnedAuthenticationResource(certificateCredential as IDisposable, certificate);
                    return certificateCredential;
                }
                catch(Exception ex)
                {
                    List<Exception> errors = new() { ex };
                    try { (certificateCredential as IDisposable)?.Dispose(); }
                    catch(Exception cleanup) { errors.Add(cleanup); }
                    try { certificate.Dispose(); }
                    catch(Exception cleanup) { errors.Add(cleanup); }
                    if(errors.Count > 1) { throw new AggregateException("Certificate authentication initialization and disposal failed.", errors); }
                    throw;
                }

            case SharePointAuthenticationMode.MANAGED_IDENTITY:
                ManagedIdentityId managedIdentity = string.IsNullOrWhiteSpace(options.ManagedIdentityClientId)
                    ? ManagedIdentityId.SystemAssigned
                    : ManagedIdentityId.FromUserAssignedClientId(options.ManagedIdentityClientId);
                TokenCredential managedCredential = new ManagedIdentityCredential(managedIdentity);
                ownedResource = managedCredential as IDisposable;
                return managedCredential;

            case SharePointAuthenticationMode.DEFAULT_AZURE_CREDENTIALS:
                DefaultAzureCredentialOptions defaultOptions = new()
                {
                    ManagedIdentityClientId = options.ManagedIdentityClientId
                };
                if(authorityHost is not null) { defaultOptions.AuthorityHost = authorityHost; }
                TokenCredential defaultCredential = new DefaultAzureCredential(defaultOptions);
                ownedResource = defaultCredential as IDisposable;
                return defaultCredential;

            default:
                throw new ArgumentOutOfRangeException(nameof(options.Mode), options.Mode, "Unsupported SharePoint authentication mode.");
        }
    }


    /// <summary>Validates the SharePoint target settings.</summary>
    /// <param name="target">The SharePoint target to validate.</param>
    private static void _ValidateTarget(SharePointTarget target)
    {
        bool drive = !string.IsNullOrWhiteSpace(target.DriveId);
        bool siteId = !string.IsNullOrWhiteSpace(target.SiteId);
        bool siteUrl = !string.IsNullOrWhiteSpace(target.SiteUrl);
        bool sitePath = !string.IsNullOrWhiteSpace(target.HostName) || !string.IsNullOrWhiteSpace(target.SitePath);
        int forms = (drive ? 1 : 0) + (siteId ? 1 : 0) + (siteUrl ? 1 : 0) + (sitePath ? 1 : 0);

        if(forms != 1)
        {
            throw new ArgumentException("Specify exactly one SharePoint target: DriveId, SiteId, SiteUrl, or HostName plus SitePath.", nameof(target));
        }
        if(sitePath && (string.IsNullOrWhiteSpace(target.HostName) || string.IsNullOrWhiteSpace(target.SitePath)))
        {
            throw new ArgumentException("HostName and SitePath must be specified together.", nameof(target));
        }
        if(drive && !string.IsNullOrWhiteSpace(target.LibraryName))
        {
            throw new ArgumentException("LibraryName cannot be combined with a direct DriveId.", nameof(target));
        }
        if(siteUrl && (!Uri.TryCreate(target.SiteUrl, UriKind.Absolute, out Uri? uri) ||
                       (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp)))
        {
            throw new ArgumentException("SiteUrl must be an absolute HTTP or HTTPS URL.", nameof(target));
        }
    }


    /// <summary>Validates the SharePoint adapter options.</summary>
    /// <param name="options">The adapter options to validate.</param>
    private static void _ValidateOptions(SharePointAdapterOptions options)
    {
        if(options.SimpleUploadLimit < 0 || options.SimpleUploadLimit > SharePointAdapterOptions.DEFAULT_SIMPLE_UPLOAD_LIMIT)
        {
            throw new ArgumentOutOfRangeException(nameof(options.SimpleUploadLimit),
                                                  options.SimpleUploadLimit,
                                                  $"The simple upload limit must be between zero and {SharePointAdapterOptions.DEFAULT_SIMPLE_UPLOAD_LIMIT} bytes.");
        }
        if(options.UploadSliceSize <= 0 || options.UploadSliceSize % (320 * 1024) != 0 || options.UploadSliceSize >= 60 * 1024 * 1024)
        {
            throw new ArgumentOutOfRangeException(nameof(options.UploadSliceSize),
                                                  options.UploadSliceSize,
                                                  "The upload slice size must be a positive multiple of 320 KiB and smaller than 60 MiB.");
        }
        if(options.MaxUploadRetries < 0) { throw new ArgumentOutOfRangeException(nameof(options.MaxUploadRetries)); }
        if(options.GraphBaseUrl is not null && (!Uri.TryCreate(options.GraphBaseUrl, UriKind.Absolute, out Uri? uri) || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp)))
        {
            throw new ArgumentException("GraphBaseUrl must be an absolute HTTP or HTTPS URL.", nameof(options.GraphBaseUrl));
        }
    }


    /// <summary>Validates the SharePoint authentication settings.</summary>
    /// <param name="options">The authentication options to validate.</param>
    private static void _ValidateAuthentication(SharePointAuthenticationOptions options)
    {
        if(!Enum.IsDefined(typeof(SharePointAuthenticationMode), options.Mode))
        {
            throw new ArgumentOutOfRangeException(nameof(options.Mode));
        }
        _ = _ValidateScopes(options.Scopes);

        bool requiresApp = options.Mode is SharePointAuthenticationMode.INTERACTIVE_BROWSER or SharePointAuthenticationMode.DEVICE_CODE or SharePointAuthenticationMode.CLIENT_SECRET or SharePointAuthenticationMode.CLIENT_CERTIFICATE;
        if(requiresApp)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(options.TenantId);
            ArgumentException.ThrowIfNullOrWhiteSpace(options.ClientId);
        }
        if(options.Mode == SharePointAuthenticationMode.INTERACTIVE_BROWSER)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(options.RedirectUri);
            _ = new Uri(options.RedirectUri, UriKind.Absolute);
        }
        if(options.Mode == SharePointAuthenticationMode.CLIENT_SECRET)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(options.ClientSecret);
        }
        if(options.Mode == SharePointAuthenticationMode.CLIENT_CERTIFICATE)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(options.CertificatePath);
        }
        if(options.AuthorityHost is not null) { _ = new Uri(options.AuthorityHost, UriKind.Absolute); }
    }


    /// <summary>Validates the Microsoft Graph scopes.</summary>
    /// <param name="scopes">The scopes to validate.</param>
    /// <returns>Returns the validated scopes.</returns>
    private static string[] _ValidateScopes(IReadOnlyList<string> scopes)
    {
        ArgumentNullException.ThrowIfNull(scopes);
        string[] result = scopes.Where(i => !string.IsNullOrWhiteSpace(i)).Select(i => i.Trim()).Distinct(StringComparer.Ordinal).ToArray();
        if(result.Length == 0) { throw new ArgumentException("At least one Microsoft Graph scope is required.", nameof(scopes)); }
        return result;
    }


    /// <summary>Clones a SharePoint target.</summary>
    /// <param name="value">The SharePoint target to clone.</param>
    /// <returns>Returns the cloned SharePoint target.</returns>
    private static SharePointTarget _Clone(SharePointTarget value)
    {
        return new SharePointTarget() { DriveId = value.DriveId,
                                        SiteId = value.SiteId,
                                        SiteUrl = value.SiteUrl,
                                        HostName = value.HostName,
                                        SitePath = value.SitePath,
                                        LibraryName = value.LibraryName };
    }


    /// <summary>Clones a SharePoint adapter options instance.</summary>
    /// <param name="value">The SharePoint adapter options instance to clone.</param>
    /// <returns>Returns the cloned SharePoint adapter options instance.</returns>
    private static SharePointAdapterOptions _Clone(SharePointAdapterOptions value)
    {
        return new SharePointAdapterOptions() { SimpleUploadLimit = value.SimpleUploadLimit,
                                                UploadSliceSize = value.UploadSliceSize,
                                                MaxUploadRetries = value.MaxUploadRetries,
                                                GraphBaseUrl = value.GraphBaseUrl };
    }


    /// <summary>Clones a SharePoint authentication options instance.</summary>
    /// <param name="value">The SharePoint authentication options instance to clone.</param>
    /// <returns>Returns the cloned SharePoint authentication options instance.</returns>
    private static SharePointAuthenticationOptions _Clone(SharePointAuthenticationOptions value)
    {
        return new SharePointAuthenticationOptions() { Mode = value.Mode,
                                                       TenantId = value.TenantId,
                                                       ClientId = value.ClientId,
                                                       ClientSecret = value.ClientSecret,
                                                       RedirectUri = value.RedirectUri,
                                                       CertificatePath = value.CertificatePath,
                                                       CertificatePassword = value.CertificatePassword,
                                                       ManagedIdentityClientId = value.ManagedIdentityClientId,
                                                       Scopes = value.Scopes.ToArray(),
                                                       AuthorityHost = value.AuthorityHost,
                                                       DeviceCodeCallback = value.DeviceCodeCallback };
    }


    /// <summary>Creates a SharePoint element info from a Microsoft Graph DriveItem.</summary>
    /// <param name="item">The Microsoft Graph DriveItem.</param>
    /// <param name="path">The path of the item.</param>
    /// <returns>Returns the created SharePoint element info.</returns>
    private static _SharePointElementInfo _FromDriveItem(DriveItem item, string path)
    {
        string id = item.Id ?? throw new IOException($"SharePoint item '{path}' did not return an ID.");
        bool isDirectory = item.Folder is not null;

        return new _SharePointElementInfo(id, path == "/" ? "/" : item.Name ?? _GetName(path), path, isDirectory, Math.Max(0, item.Size ?? 0), item.CreatedDateTime, item.LastModifiedDateTime, isDirectory ? null : item.File?.MimeType, item.ETag);
    }


    /// <summary>Disposes the Microsoft Graph client if it is disposable.</summary>
    /// <param name="graph">The Microsoft Graph client to dispose.</param>
    private static void _DisposeGraph(GraphServiceClient graph)
    {
        if((object) graph is IDisposable graphDisposable)
        {
            graphDisposable.Dispose();
        }
        else if(graph.RequestAdapter is IDisposable adapterDisposable)
        {
            adapterDisposable.Dispose();
        }
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // internal properties                                                                                              //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Gets the SharePoint target used to initialize the adapter.</summary>
    internal SharePointTarget _Target
    {
        get { return _Clone(_TargetBuffer); }
    }


    /// <summary>Gets the authentication settings used to initialize the adapter.</summary>
    internal SharePointAuthenticationOptions? _Authentication
    {
        get { return _AuthenticationBuffer is null ? null : _Clone(_AuthenticationBuffer); }
    }


    /// <summary>Gets the transfer and endpoint settings used by the adapter.</summary>
    internal SharePointAdapterOptions _Options
    {
        get { return _Clone(_OptionsBuffer); }
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // internal methods                                                                                                 //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Resolves a SharePoint path relative to an element.</summary>
    /// <param name="element">The element to resolve the path relative to.</param>
    /// <param name="path">The SharePoint path to resolve.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>A tuple containing the parent directory and the name of the element.</returns>
    internal async Task<(IDirectory Directory, string Name)> _ResolvePathAsync(IElement element, string path, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(element);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        string input = path.Replace('\\', '/');
        string trimmed = input.TrimEnd('/');
        if(trimmed.Length == 0) { throw new ArgumentException("The path does not contain an element name.", nameof(path)); }

        string finalSegment = trimmed[(trimmed.LastIndexOf('/') + 1)..];
        if(finalSegment is "." or "..") { throw new ArgumentException("The path must end with an element name.", nameof(path)); }

        string basePath = element is IDirectory ? element.Path : _GetParentPath(element.Path);
        string destinationPath = _NormalizePath(basePath, input);
        string parentPath = _GetParentPath(destinationPath);

        _SharePointElementInfo? parent = await _GetInfoAsync(parentPath, cancellationToken).ConfigureAwait(false);
        if(parent is null || !parent.Value.IsDirectory) { throw new DirectoryNotFoundException($"SharePoint directory '{parentPath}' was not found."); }

        return (new SharePointDirectory(this, parent.Value), _GetName(destinationPath));
    }


    /// <summary>Gets the SharePoint element info for a path.</summary>
    /// <param name="path">The SharePoint path.</param>
    /// <returns>The SharePoint element info, or null if the element does not exist.</returns>
    internal _SharePointElementInfo? _GetInfo(string path)
    {
        return _GetInfoAsync(path, CancellationToken.None).GetAwaiter().GetResult();
    }


    /// <summary>Gets the SharePoint element info for a path.</summary>
    /// <param name="path">The SharePoint path.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>The SharePoint element info, or null if the element does not exist.</returns>
    internal async Task<_SharePointElementInfo?> _GetInfoAsync(string path, CancellationToken cancellationToken)
    {
        using IDisposable operation = _Lifetime._Enter(this);
        return await _GetInfoCoreAsync(path, cancellationToken).ConfigureAwait(false);
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // private methods                                                                                                  //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Gets metadata within an already admitted operation.</summary>
    /// <param name="path">The SharePoint path.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>The element metadata, or null when the path does not exist.</returns>
    private async Task<_SharePointElementInfo?> _GetInfoCoreAsync(string path, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        string normalized = _NormalizePath("/", path);
        if(normalized == "/") { return _RootInfo; }

        try
        {
            DriveItem? item = await _Graph.Drives[_DriveId]
                .Items["root"]
                .ItemWithPath(normalized.TrimStart('/'))
                .GetAsync(cancellationToken: cancellationToken)
                .ConfigureAwait(false);
            return item is null ? null : _FromDriveItem(item, normalized);
        }
        catch(ODataError ex) when(ex.ResponseStatusCode == 404)
        {
            return null;
        }
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // internal methods                                                                                                 //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Gets the listing of a SharePoint directory.</summary>
    /// <param name="directory">The SharePoint directory.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>The listing of the SharePoint directory.</returns>
    internal async Task<IReadOnlyList<_SharePointElementInfo>> _GetListingAsync(_SharePointElementInfo directory, CancellationToken cancellationToken)
    {
        using IDisposable operation = _Lifetime._Enter(this);
        if(!directory.IsDirectory) { throw new ArgumentException("The SharePoint element is not a directory.", nameof(directory)); }

        List<_SharePointElementInfo> result = new();
        var page = await _Graph.Drives[_DriveId].Items[directory.Id].Children
            .GetAsync(cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        while(page is not null)
        {
            if(page.Value is not null)
            {
                foreach(DriveItem item in page.Value)
                {
                    if(item.Deleted is not null) { continue; }
                    result.Add(_FromDriveItem(item, _NormalizePath(directory.Path, item.Name ?? item.Id ?? "item")));
                }
            }

            if(string.IsNullOrWhiteSpace(page.OdataNextLink)) { break; }
            page = await _Graph.Drives[_DriveId].Items[directory.Id].Children
                .WithUrl(page.OdataNextLink)
                .GetAsync(cancellationToken: cancellationToken)
                .ConfigureAwait(false);
        }

        return result;
    }


    /// <summary>Creates a SharePoint element from its info.</summary>
    /// <param name="info">The SharePoint element info.</param>
    /// <returns>The created SharePoint element.</returns>
    internal IElement _CreateElement(_SharePointElementInfo info)
    {
        return info.IsDirectory ? new SharePointDirectory(this, info) : new SharePointFile(this, info);
    }


    /// <summary>Downloads a SharePoint file into an independent read-only snapshot.</summary>
    /// <param name="itemId">The ID of the SharePoint item.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>A stream for reading the SharePoint file.</returns>
    internal async Task<Stream> _OpenReadAsync(string itemId, CancellationToken cancellationToken)
    {
        using IDisposable operation = _Lifetime._Enter(this);
        return await _BufferedReadStream.CreateAsync(async token =>
        {
            Stream? stream = await _Graph.Drives[_DriveId].Items[itemId].Content.GetAsync(cancellationToken: token).ConfigureAwait(false);
            return stream ?? throw new IOException($"SharePoint item '{itemId}' did not return a content stream.");
        }, cancellationToken).ConfigureAwait(false);
    }


    /// <summary>Writes a SharePoint file from a stream.</summary>
    /// <param name="path">The path of the SharePoint file.</param>
    /// <param name="source">The source stream.</param>
    /// <param name="overwrite">Whether to overwrite an existing file.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>The info of the written SharePoint file.</returns>
    internal async Task<_SharePointElementInfo> _WriteFileAsync(string path, Stream source, bool overwrite, CancellationToken cancellationToken)
    {
        using IDisposable operation = _Lifetime._Enter(this);
        ArgumentNullException.ThrowIfNull(source);
        if(!source.CanRead) { throw new ArgumentException("The source stream is not readable.", nameof(source)); }
        if(!source.CanSeek) { throw new ArgumentException("The source stream must be seekable.", nameof(source)); }

        string normalized = _NormalizePath("/", path);
        if(normalized == "/") { throw new IOException("A file cannot replace the SharePoint document-library root."); }

        _SharePointElementInfo? existing = await _GetInfoCoreAsync(normalized, cancellationToken).ConfigureAwait(false);
        if(existing is not null)
        {
            if(existing.Value.IsDirectory) { throw new IOException($"A SharePoint directory named '{normalized}' already exists."); }
            if(!overwrite) { throw new IOException($"SharePoint file '{normalized}' already exists."); }
        }

        long length = source.Length - source.Position;
        if(length < 0) { throw new IOException("The source stream has an invalid position."); }

        if(length <= _OptionsBuffer.SimpleUploadLimit)
        {
            var content = _Graph.Drives[_DriveId].Items["root"].ItemWithPath(normalized.TrimStart('/')).Content;
            UriBuilder uri = new(content.ToPutRequestInformation(source).URI);
            string query = uri.Query.TrimStart('?');
            uri.Query = (query.Length == 0 ? string.Empty : query + "&") + "@microsoft.graph.conflictBehavior=" + (overwrite ? "replace" : "fail");
            DriveItem? uploaded = await content.WithUrl(uri.Uri.AbsoluteUri).PutAsync(source, cancellationToken: cancellationToken).ConfigureAwait(false);
            if(uploaded is null) { throw new IOException($"Upload of SharePoint file '{normalized}' returned no item."); }

            return _FromDriveItem(uploaded, normalized);
        }

        await _UploadLargeFileAsync(normalized, source, length, overwrite, cancellationToken).ConfigureAwait(false);
        _SharePointElementInfo? result = await _GetInfoCoreAsync(normalized, cancellationToken).ConfigureAwait(false);

        return result ?? throw new IOException($"SharePoint file '{normalized}' was not found after upload.");
    }


    /// <summary>Creates a SharePoint directory tree for a path.</summary>
    /// <param name="path">The path of the SharePoint directory.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>The info of the created SharePoint directory.</returns>
    internal async Task<_SharePointElementInfo> _CreateDirectoryTreeAsync(string path, CancellationToken cancellationToken)
    {
        using IDisposable operation = _Lifetime._Enter(this);
        string normalized = _NormalizePath("/", path);
        if(normalized == "/") { return _RootInfo; }

        string currentPath = "/";
        _SharePointElementInfo current = _RootInfo;
        foreach(string segment in normalized.Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            currentPath = _NormalizePath(currentPath, segment);
            _SharePointElementInfo? existing = await _GetInfoCoreAsync(currentPath, cancellationToken).ConfigureAwait(false);
            if(existing is not null)
            {
                if(!existing.Value.IsDirectory) { throw new IOException($"A SharePoint file named '{currentPath}' already exists."); }
                current = existing.Value;
                continue;
            }

            DriveItem body = new()
            {
                Name = segment,
                Folder = new Folder(),
                AdditionalData = new Dictionary<string, object>() { { "@microsoft.graph.conflictBehavior", "fail" } }
            };
            try
            {
                DriveItem? created = await _Graph.Drives[_DriveId].Items[current.Id].Children.PostAsync(body, cancellationToken: cancellationToken).ConfigureAwait(false);
                if(created is null) { throw new IOException($"Creation of SharePoint directory '{currentPath}' returned no item."); }
                current = _FromDriveItem(created, currentPath);
            }
            catch(ODataError ex) when(ex.ResponseStatusCode == 409 && string.Equals(ex.Error?.Code, "nameAlreadyExists", StringComparison.OrdinalIgnoreCase))
            {
                _SharePointElementInfo? concurrent = await _GetInfoCoreAsync(currentPath, cancellationToken).ConfigureAwait(false);
                if(concurrent is null) { throw; }
                if(!concurrent.Value.IsDirectory) { throw new IOException($"A SharePoint file named '{currentPath}' already exists.", ex); }
                current = concurrent.Value;
            }
        }

        return current;
    }


    /// <summary>Deletes a SharePoint element.</summary>
    /// <param name="info">The info of the SharePoint element to delete.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>Returns a task representing the asynchronous operation.</returns>
    internal async Task _DeleteAsync(_SharePointElementInfo info, CancellationToken cancellationToken)
    {
        using IDisposable operation = _Lifetime._Enter(this);
        if(info.Path == "/") { throw new InvalidOperationException("The SharePoint document-library root cannot be deleted."); }

        await _Graph.Drives[_DriveId].Items[info.Id].DeleteAsync(cancellationToken: cancellationToken).ConfigureAwait(false);
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // private methods                                                                                                  //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Resolves the target SharePoint drive and site.</summary>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>A tuple containing the drive ID, site ID, library name, and web URL.</returns>
    private async Task<(string DriveId, string? SiteId, string? LibraryName, string? WebUrl)> _ResolveTargetAsync(CancellationToken cancellationToken)
    {
        if(!string.IsNullOrWhiteSpace(_TargetBuffer.DriveId))
        {
            Drive? direct = await _Graph.Drives[_TargetBuffer.DriveId].GetAsync(cancellationToken: cancellationToken).ConfigureAwait(false);
            if(direct?.Id is null) { throw new DirectoryNotFoundException($"SharePoint drive '{_TargetBuffer.DriveId}' was not found."); }
            return (direct.Id, null, direct.Name, direct.WebUrl);
        }

        string siteId;
        if(!string.IsNullOrWhiteSpace(_TargetBuffer.SiteId))
        {
            Site? site = await _Graph.Sites[_TargetBuffer.SiteId].GetAsync(cancellationToken: cancellationToken).ConfigureAwait(false);
            siteId = site?.Id ?? throw new DirectoryNotFoundException($"SharePoint site '{_TargetBuffer.SiteId}' was not found.");
        }
        else
        {
            string host;
            string path;
            if(!string.IsNullOrWhiteSpace(_TargetBuffer.SiteUrl))
            {
                Uri uri = new(_TargetBuffer.SiteUrl, UriKind.Absolute);
                host = uri.Host;
                path = string.IsNullOrWhiteSpace(uri.AbsolutePath)
                    ? "/"
                    : Uri.UnescapeDataString(uri.AbsolutePath);
            }
            else
            {
                host = _TargetBuffer.HostName!;
                path = _TargetBuffer.SitePath!;
            }

            path = "/" + path.Trim('/');
            string identifier = path == "/" ? host : $"{host}:{path}";
            Site? site = await _Graph.Sites[identifier].GetAsync(cancellationToken: cancellationToken).ConfigureAwait(false);
            siteId = site?.Id ?? throw new DirectoryNotFoundException($"SharePoint site '{identifier}' was not found.");
        }

        if(string.IsNullOrWhiteSpace(_TargetBuffer.LibraryName))
        {
            Drive? drive = await _Graph.Sites[siteId].Drive.GetAsync(cancellationToken: cancellationToken).ConfigureAwait(false);
            if(drive?.Id is null) { throw new DirectoryNotFoundException($"The default document library of SharePoint site '{siteId}' was not found."); }
            return (drive.Id, siteId, drive.Name, drive.WebUrl);
        }

        var page = await _Graph.Sites[siteId].Drives.GetAsync(cancellationToken: cancellationToken).ConfigureAwait(false);
        while(page is not null)
        {
            Drive? drive = page.Value?.FirstOrDefault(i => string.Equals(i.Name, _TargetBuffer.LibraryName, StringComparison.OrdinalIgnoreCase));
            if(drive?.Id is not null) { return (drive.Id, siteId, drive.Name, drive.WebUrl); }
            if(string.IsNullOrWhiteSpace(page.OdataNextLink)) { break; }
            page = await _Graph.Sites[siteId].Drives.WithUrl(page.OdataNextLink)
                .GetAsync(cancellationToken: cancellationToken)
                .ConfigureAwait(false);
        }

        throw new DirectoryNotFoundException($"Document library '{_TargetBuffer.LibraryName}' was not found in SharePoint site '{siteId}'.");
    }


    /// <summary>Gets the info of the root of the SharePoint drive.</summary>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>The info of the root of the SharePoint drive.</returns>
    private async Task<_SharePointElementInfo> _GetRootInfoAsync(CancellationToken cancellationToken)
    {
        DriveItem? root = await _Graph.Drives[_DriveId].Root.GetAsync(cancellationToken: cancellationToken).ConfigureAwait(false);
        return root is null
            ? throw new DirectoryNotFoundException($"The root of SharePoint drive '{_DriveId}' was not found.")
            : _FromDriveItem(root, "/");
    }


    /// <summary>Uploads a large file to SharePoint using an upload session.</summary>
    /// <param name="path">The path of the file to upload.</param>
    /// <param name="source">The source stream of the file.</param>
    /// <param name="length">The length of the file.</param>
    /// <param name="overwrite">Whether to overwrite the file if it exists.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>Returns a task representing the asynchronous operation.</returns>
    private async Task _UploadLargeFileAsync(string path, Stream source, long length, bool overwrite, CancellationToken cancellationToken)
    {
        DriveUpload.CreateUploadSessionPostRequestBody request = new()
        {
            Item = new DriveItemUploadableProperties
            {
                AdditionalData = new Dictionary<string, object>() { { "@microsoft.graph.conflictBehavior", overwrite ? "replace" : "fail" } }
            }
        };

        UploadSession? session = await _Graph.Drives[_DriveId].Items["root"]
                                                              .ItemWithPath(path.TrimStart('/'))
                                                              .CreateUploadSession
                                                              .PostAsync(request, cancellationToken: cancellationToken)
                                                              .ConfigureAwait(false);
        if(string.IsNullOrWhiteSpace(session?.UploadUrl)) { throw new IOException($"SharePoint did not return an upload URL for '{path}'."); }

        string uploadUrl = session.UploadUrl;
        long uploaded = 0;
        byte[] buffer = new byte[_OptionsBuffer.UploadSliceSize];
        try
        {
            while(uploaded < length)
            {
                cancellationToken.ThrowIfCancellationRequested();
                int required = (int) Math.Min(buffer.Length, length - uploaded);
                int count = 0;
                while(count < required)
                {
                    int read = await source.ReadAsync(buffer.AsMemory(count, required - count), cancellationToken).ConfigureAwait(false);
                    if(read == 0) { throw new EndOfStreamException("The source stream ended before its reported length."); }
                    count += read;
                }

                await _SendUploadFragmentAsync(uploadUrl, buffer, count, uploaded, length, cancellationToken).ConfigureAwait(false);
                uploaded += count;
            }
        }
        catch
        {
            try
            {
                using HttpResponseMessage response = await _UploadClient.DeleteAsync(uploadUrl, CancellationToken.None).ConfigureAwait(false);
            }
            catch(Exception) {}
            throw;
        }
    }


    /// <summary>Sends a fragment of a large file to SharePoint using an upload session.</summary>
    /// <param name="uploadUrl">The upload URL of the session.</param>
    /// <param name="buffer">The buffer containing the fragment data.</param>
    /// <param name="count">The number of bytes to send from the buffer.</param>
    /// <param name="offset">The offset of the fragment within the total file.</param>
    /// <param name="totalLength">The total length of the file.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>Returns a task representing the asynchronous operation.</returns>
    private async Task _SendUploadFragmentAsync(string uploadUrl, byte[] buffer, int count, long offset, long totalLength, CancellationToken cancellationToken)
    {
        for(int attempt = 0; ; attempt++)
        {
            using HttpRequestMessage request = new(HttpMethod.Put, uploadUrl);
            request.Content = new ByteArrayContent(buffer, 0, count);
            request.Content.Headers.ContentLength = count;
            request.Content.Headers.ContentRange = new ContentRangeHeaderValue(offset, offset + count - 1, totalLength);

            using HttpResponseMessage response = await _UploadClient
                .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
                .ConfigureAwait(false);
            if(response.IsSuccessStatusCode) { return; }

            bool transient = response.StatusCode == HttpStatusCode.RequestTimeout ||
                             (int) response.StatusCode == 429 ||
                             (int) response.StatusCode >= 500;
            if(!transient || attempt >= _OptionsBuffer.MaxUploadRetries)
            {
                string details = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
                throw new HttpRequestException(
                    $"SharePoint upload fragment failed with HTTP {(int) response.StatusCode} ({response.ReasonPhrase}). {details}",
                    null,
                    response.StatusCode);
            }

            TimeSpan delay = response.Headers.RetryAfter?.Delta ?? TimeSpan.FromSeconds(Math.Min(30, 1 << Math.Min(attempt, 5)));
            await Task.Delay(delay, cancellationToken).ConfigureAwait(false);
        }
    }


    /// <summary>Disposes all owned resources after active operations have finished or initialization has failed.</summary>
    private void _DisposeResources()
    {
        List<Exception> errors = new();
        try { _UploadClient.Dispose(); }
        catch(Exception ex) { errors.Add(ex); }
        try { if(_OwnsGraph && _Graph is not null) { _DisposeGraph(_Graph); } }
        catch(Exception ex) { errors.Add(ex); }
        try { _OwnedCredential?.Dispose(); }
        catch(Exception ex) { errors.Add(ex); }
        if(errors.Count != 0) { throw new AggregateException("SharePoint resource disposal failed.", errors); }
    }


    /// <summary>Throws an exception if the adapter has been disposed.</summary>
    private void _ThrowIfDisposed()
    {
        _Lifetime._ThrowIfClosing(this);
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // public properties                                                                                                //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Gets the initialized Microsoft Graph client.</summary>
    /// <remarks>Direct client calls are not tracked by the adapter lifetime. Do not mutate or dispose the client while the adapter is in use.</remarks>
    public GraphServiceClient GraphClient
    {
        get { _ThrowIfDisposed(); return _Graph; }
    }


    /// <summary>Gets the Graph drive ID of the selected document library.</summary>
    public string DriveId
    {
        get { return _DriveId; }
    }


    /// <summary>Gets the Graph site ID, when the target was resolved through a site.</summary>
    public string? SiteId
    {
        get { return _SiteId; }
    }


    /// <summary>Gets the selected document-library name.</summary>
    public string? LibraryName
    {
        get { return _LibraryName; }
    }


    /// <summary>Gets the web URL of the selected document library, when returned by Graph.</summary>
    public string? WebUrl
    {
        get { return _WebUrl; }
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // [interface] IAdapter                                                                                             //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <inheritdoc />
    public IDirectory OpenDirectory(string path = ".")
    {
        _ThrowIfDisposed();
        string normalized = _NormalizePath("/", path);
        _SharePointElementInfo? info = _GetInfo(normalized);

        if(info is null || !info.Value.IsDirectory) { throw new DirectoryNotFoundException($"SharePoint directory '{normalized}' was not found."); }

        return new SharePointDirectory(this, info.Value);
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // [interface] IDisposable                                                                                          //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <inheritdoc />
    public void Dispose()
    {
        DisposeAsync().AsTask().GetAwaiter().GetResult();
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // [interface] IAsyncDisposable                                                                                     //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Closes the adapter after all admitted operations have finished.</summary>
    /// <returns>A task representing completion of resource disposal.</returns>
    public ValueTask DisposeAsync()
    {
        return new ValueTask(_Lifetime._CloseAsync(_DisposeResources));
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // [class] _OwnedAuthenticationResource                                                                             //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>This class represents a collection of authentication resources that are owned and should be disposed together.</summary>
    private sealed class _OwnedAuthenticationResource: IDisposable
    {
        //////////////////////////////////////////////////////////////////////////////////////////////////////////////////
        // private members                                                                                              //
        //////////////////////////////////////////////////////////////////////////////////////////////////////////////////

        /// <summary>The collection of resources to dispose.</summary>
        private readonly IDisposable[] _Resources;

        /// <summary>Indicates whether the resources have been disposed.</summary>
        private int _Disposed;



        //////////////////////////////////////////////////////////////////////////////////////////////////////////////////
        // constructors                                                                                                 //
        //////////////////////////////////////////////////////////////////////////////////////////////////////////////////

        /// <summary>Creates a new instance of this class.</summary>
        /// <param name="resources">The collection of resources to dispose.</param>
        public _OwnedAuthenticationResource(params IDisposable?[] resources)
        {
            _Resources = resources.Where(i => i is not null).Cast<IDisposable>().ToArray();
        }



        //////////////////////////////////////////////////////////////////////////////////////////////////////////////////
        // [interface] IDisposable                                                                                      //
        //////////////////////////////////////////////////////////////////////////////////////////////////////////////////

        /// <inheritdoc />
        public void Dispose()
        {
            if(Interlocked.Exchange(ref _Disposed, 1) != 0) { return; }
            foreach(IDisposable i in _Resources)
            {
                try
                {
                    i.Dispose();
                }
                catch(Exception) {}
            }
        }
    }
}
