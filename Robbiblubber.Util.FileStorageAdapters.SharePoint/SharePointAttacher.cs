namespace Robbiblubber.Util.FileStorageAdapters.SharePoint;

using System.Globalization;



/// <summary>This class creates initialized SharePoint adapter attachments.</summary>
public sealed class SharePointAttacher: IConfigurableAttacher, IAttacher
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // private static methods                                                                                           //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Gets the value of an option from the command-line arguments.</summary>
    /// <param name="arguments">The command-line arguments.</param>
    /// <param name="index">The current index in the arguments list.</param>
    /// <returns>The value of the option.</returns>
    private static string _GetOptionValue(IReadOnlyList<string> arguments, ref int index)
    {
        if(++index >= arguments.Count) { throw new ArgumentException($"Option '{arguments[index - 1]}' requires a value."); }
        return arguments[index];
    }


    /// <summary>Sets the authentication mode in the options, ensuring no conflicts.</summary>
    /// <param name="options">The options to set the authentication mode in.</param>
    /// <param name="mode">The authentication mode to set.</param>
    /// <param name="option">The command-line option that specified the authentication mode.</param>
    private static void _SetAuthentication(_Options options, SharePointAuthenticationMode mode, string option)
    {
        if(options.AuthenticationSpecified)
        {
            throw new ArgumentException($"Authentication option '{option}' cannot be combined with another authentication mode.");
        }
        options.AuthenticationMode = mode;
        options.AuthenticationSpecified = true;
    }


    /// <summary>Parses a string as a long integer, ensuring it is non-negative and within an optional maximum.</summary>
    /// <param name="value">The string value to parse.</param>
    /// <param name="description">A description of the value, used in error messages.</param>
    /// <param name="maximum">The optional maximum value.</param>
    /// <returns>The parsed long integer.</returns>
    private static long _ParseLong(string value, string description, long maximum = long.MaxValue)
    {
        if(!long.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out long result) || result < 0 || result > maximum)
        {
            throw new ArgumentException($"'{value}' is not a valid {description}.");
        }
        return result;
    }


    /// <summary>Parses a string as an integer, ensuring it is non-negative.</summary>
    /// <param name="value">The string value to parse.</param>
    /// <param name="description">A description of the value, used in error messages.</param>
    /// <returns>The parsed integer.</returns>
    private static int _ParseInt(string value, string description)
    {
        if(!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int result) || result < 0)
        {
            throw new ArgumentException($"'{value}' is not a valid {description}.");
        }
        return result;
    }


    /// <summary>Parses the command-line arguments into an options object.</summary>
    /// <param name="arguments">The command-line arguments.</param>
    /// <returns>The parsed options object.</returns>
    private static _Options _ParseArguments(IReadOnlyList<string> arguments)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        _Options options = new();

        for(int i = 0; i < arguments.Count; i++)
        {
            string argument = arguments[i];
            switch(argument)
            {
                case "--drive":
                    if(options.TargetSpecified) { throw new ArgumentException("The SharePoint target was specified more than once."); }
                    options.DriveId = _GetOptionValue(arguments, ref i);
                    options.TargetSpecified = true;
                    break;

                case "--site-id":
                    if(options.TargetSpecified) { throw new ArgumentException("The SharePoint target was specified more than once."); }
                    options.SiteId = _GetOptionValue(arguments, ref i);
                    options.TargetSpecified = true;
                    break;

                case "--library":
                    if(options.LibrarySpecified) { throw new ArgumentException("Option '--library' was specified more than once."); }
                    options.LibraryName = _GetOptionValue(arguments, ref i);
                    options.LibrarySpecified = true;
                    break;

                case "--interactive":
                case "--login":
                case "-a":
                    _SetAuthentication(options, SharePointAuthenticationMode.INTERACTIVE_BROWSER, argument);
                    break;

                case "--device-code":
                    _SetAuthentication(options, SharePointAuthenticationMode.DEVICE_CODE, argument);
                    break;

                case "--client-secret":
                    _SetAuthentication(options, SharePointAuthenticationMode.CLIENT_SECRET, argument);
                    break;

                case "--secret":
                    _SetAuthentication(options, SharePointAuthenticationMode.CLIENT_SECRET, argument);
                    options.ClientSecret = _GetOptionValue(arguments, ref i);
                    break;

                case "--certificate":
                    _SetAuthentication(options, SharePointAuthenticationMode.CLIENT_CERTIFICATE, argument);
                    options.CertificatePath = _GetOptionValue(arguments, ref i);
                    break;

                case "--managed-identity":
                    _SetAuthentication(options, SharePointAuthenticationMode.MANAGED_IDENTITY, argument);
                    break;

                case "--default-credential":
                    _SetAuthentication(options, SharePointAuthenticationMode.DEFAULT_AZURE_CREDENTIALS, argument);
                    break;

                case "--tenant":
                    if(options.TenantSpecified) { throw new ArgumentException("Option '--tenant' was specified more than once."); }
                    options.TenantId = _GetOptionValue(arguments, ref i);
                    options.TenantSpecified = true;
                    break;

                case "--client":
                    if(options.ClientSpecified) { throw new ArgumentException("Option '--client' was specified more than once."); }
                    options.ClientId = _GetOptionValue(arguments, ref i);
                    options.ClientSpecified = true;
                    break;

                case "--redirect":
                    if(options.RedirectSpecified) { throw new ArgumentException("Option '--redirect' was specified more than once."); }
                    options.RedirectUri = _GetOptionValue(arguments, ref i);
                    options.RedirectSpecified = true;
                    break;

                case "--certificate-password":
                    if(options.CertificatePasswordSpecified) { throw new ArgumentException("Option '--certificate-password' was specified more than once."); }
                    options.CertificatePassword = _GetOptionValue(arguments, ref i);
                    options.CertificatePasswordSpecified = true;
                    break;

                case "--managed-client-id":
                    if(options.ManagedClientSpecified) { throw new ArgumentException("Option '--managed-client-id' was specified more than once."); }
                    options.ManagedIdentityClientId = _GetOptionValue(arguments, ref i);
                    options.ManagedClientSpecified = true;
                    break;

                case "--scope":
                    options.Scopes.Add(_GetOptionValue(arguments, ref i));
                    break;

                case "--authority":
                    if(options.AuthoritySpecified) { throw new ArgumentException("Option '--authority' was specified more than once."); }
                    options.AuthorityHost = _GetOptionValue(arguments, ref i);
                    options.AuthoritySpecified = true;
                    break;

                case "--graph-url":
                    if(options.GraphUrlSpecified) { throw new ArgumentException("Option '--graph-url' was specified more than once."); }
                    options.GraphBaseUrl = _GetOptionValue(arguments, ref i);
                    options.GraphUrlSpecified = true;
                    break;

                case "--path":
                    if(options.InitialPathSpecified) { throw new ArgumentException("Option '--path' was specified more than once."); }
                    options.InitialPath = _GetOptionValue(arguments, ref i);
                    options.InitialPathSpecified = true;
                    break;

                case "--simple-limit":
                    if(options.SimpleLimitSpecified) { throw new ArgumentException("Option '--simple-limit' was specified more than once."); }
                    options.SimpleUploadLimit = _ParseLong(
                        _GetOptionValue(arguments, ref i),
                        "simple upload limit in bytes",
                        SharePointAdapterOptions.DEFAULT_SIMPLE_UPLOAD_LIMIT);
                    options.SimpleLimitSpecified = true;
                    break;

                case "--slice-size":
                    if(options.SliceSizeSpecified) { throw new ArgumentException("Option '--slice-size' was specified more than once."); }
                    options.UploadSliceSize = checked((int) _ParseLong(_GetOptionValue(arguments, ref i), "upload slice size in bytes", int.MaxValue));
                    options.SliceSizeSpecified = true;
                    break;

                case "--upload-retries":
                    if(options.RetriesSpecified) { throw new ArgumentException("Option '--upload-retries' was specified more than once."); }
                    options.MaxUploadRetries = _ParseInt(_GetOptionValue(arguments, ref i), "upload retry count");
                    options.RetriesSpecified = true;
                    break;

                default:
                    if(argument.StartsWith("-", StringComparison.Ordinal))
                    {
                        throw new ArgumentException($"Unknown SharePoint attachment option '{argument}'.");
                    }
                    if(options.TargetSpecified) { throw new ArgumentException("The SharePoint target was specified more than once."); }
                    options.Target = argument;
                    options.TargetSpecified = true;
                    break;
            }
        }

        if(!options.TargetSpecified) { throw new ArgumentException("A SharePoint site URL, site ID, or drive ID is required."); }
        if(options.DriveId is not null && options.LibrarySpecified) { throw new ArgumentException("--library cannot be combined with --drive."); }
        if(options.CertificatePasswordSpecified && options.AuthenticationMode != SharePointAuthenticationMode.CLIENT_CERTIFICATE)
        {
            throw new ArgumentException("--certificate-password requires --certificate.");
        }
        if(options.ManagedClientSpecified && options.AuthenticationMode is not SharePointAuthenticationMode.MANAGED_IDENTITY and not SharePointAuthenticationMode.DEFAULT_AZURE_CREDENTIALS)
        {
            throw new ArgumentException("--managed-client-id requires --managed-identity or --default-credential.");
        }
        if(options.RedirectSpecified && options.AuthenticationMode != SharePointAuthenticationMode.INTERACTIVE_BROWSER)
        {
            throw new ArgumentException("--redirect can only be used with interactive browser authentication.");
        }
        if(string.IsNullOrWhiteSpace(options.InitialPath)) { throw new ArgumentException("The initial SharePoint path must not be empty."); }
        if(options.UploadSliceSize <= 0 || options.UploadSliceSize % (320 * 1024) != 0 || options.UploadSliceSize >= 60 * 1024 * 1024)
        {
            throw new ArgumentException("The upload slice size must be a positive multiple of 320 KiB and smaller than 60 MiB.");
        }
        return options;
    }


    /// <summary>Creates a SharePoint target from the parsed options.</summary>
    /// <param name="options">The parsed options.</param>
    /// <returns>The created SharePoint target.</returns>
    private static SharePointTarget _CreateTarget(_Options options)
    {
        if(options.DriveId is not null) { return SharePointTarget.FromDriveId(options.DriveId); }
        if(options.SiteId is not null) { return SharePointTarget.FromSiteId(options.SiteId, options.LibraryName); }

        string value = options.Target!;
        if(Uri.TryCreate(value, UriKind.Absolute, out Uri? uri) && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp))
        {
            return SharePointTarget.FromSiteUrl(value, options.LibraryName);
        }

        int separator = value.IndexOf(":/", StringComparison.Ordinal);
        if(separator >= 0)
        {
            string host = value[..separator];
            string path = value[(separator + 1)..];
            return SharePointTarget.FromSitePath(host, path, options.LibraryName);
        }

        return SharePointTarget.FromSitePath(value, "/", options.LibraryName);
    }


    /// <summary>Reads a required value from the user, prompting until a non-empty value is provided.</summary>
    /// <param name="prompt">The prompt to display to the user.</param>
    /// <param name="interaction">The interaction interface to use for reading input.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>The value entered by the user.</returns>
    private static async Task<string> _ReadRequiredAsync(string prompt, IAttachInteraction interaction, CancellationToken cancellationToken)
    {
        while(true)
        {
            string? value = await interaction.ReadLineAsync(prompt, cancellationToken).ConfigureAwait(false);
            if(value is null) { throw new EndOfStreamException("Input ended while reading SharePoint authentication data."); }
            if(!string.IsNullOrWhiteSpace(value)) { return value; }
        }
    }


    /// <summary>Completes the authentication options by prompting the user for any missing required values.</summary>
    /// <param name="options">The authentication options to complete.</param>
    /// <param name="interaction">The interaction interface to use for reading input.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    private static async Task _CompleteAuthenticationAsync(_Options options, IAttachInteraction interaction, CancellationToken cancellationToken)
    {
        bool requiresApp = options.AuthenticationMode is SharePointAuthenticationMode.INTERACTIVE_BROWSER or
                                                      SharePointAuthenticationMode.DEVICE_CODE or
                                                      SharePointAuthenticationMode.CLIENT_SECRET or
                                                      SharePointAuthenticationMode.CLIENT_CERTIFICATE;
        if(requiresApp && string.IsNullOrWhiteSpace(options.TenantId))
        {
            options.TenantId = await _ReadRequiredAsync("Tenant ID: ", interaction, cancellationToken).ConfigureAwait(false);
        }
        if(requiresApp && string.IsNullOrWhiteSpace(options.ClientId))
        {
            options.ClientId = await _ReadRequiredAsync("Client ID: ", interaction, cancellationToken).ConfigureAwait(false);
        }
        if(options.AuthenticationMode == SharePointAuthenticationMode.CLIENT_SECRET && string.IsNullOrEmpty(options.ClientSecret))
        {
            options.ClientSecret = await interaction.ReadPasswordAsync("Client secret: ", cancellationToken).ConfigureAwait(false) ?? throw new EndOfStreamException("Input ended while reading the SharePoint client secret.");
        }
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // [interface] IAttacher                                                                                            //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <inheritdoc />
    public string Key
    {
        get { return "sp"; }
    }


    /// <inheritdoc />
    public async Task<(IAdapter Adapter, IDirectory Directory)> AttachAsync(IReadOnlyList<string> arguments, IAttachInteraction interaction, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(interaction);
        _Options options = _ParseArguments(arguments);
        await _CompleteAuthenticationAsync(options, interaction, cancellationToken).ConfigureAwait(false);

        SharePointAuthenticationOptions authentication = new()
        {
            Mode = options.AuthenticationMode,
            TenantId = options.TenantId,
            ClientId = options.ClientId,
            ClientSecret = options.ClientSecret,
            RedirectUri = options.RedirectUri,
            CertificatePath = options.CertificatePath,
            CertificatePassword = options.CertificatePassword,
            ManagedIdentityClientId = options.ManagedIdentityClientId,
            Scopes = options.Scopes.Count == 0
                ? new[] { SharePointAuthenticationOptions.DEFAULT_SCOPE }
                : options.Scopes.ToArray(),
            AuthorityHost = options.AuthorityHost,
            DeviceCodeCallback = (message, token) => interaction.WriteLineAsync(message.Message, token)
        };

        SharePointAdapterOptions adapterOptions = new()
        {
            SimpleUploadLimit = options.SimpleUploadLimit,
            UploadSliceSize = options.UploadSliceSize,
            MaxUploadRetries = options.MaxUploadRetries,
            GraphBaseUrl = options.GraphBaseUrl
        };

        SharePointAdapter adapter = await Task.Run(
            () => new SharePointAdapter(_CreateTarget(options), authentication, adapterOptions),
            cancellationToken).ConfigureAwait(false);

        try
        {
            return (adapter, adapter.OpenDirectory(options.InitialPath));
        }
        catch { adapter.Dispose(); throw; }
    }


    /// <inheritdoc />
    public AttachConfig CreateConfig(IAdapter adapter, IDirectory directory)
    {
        ArgumentNullException.ThrowIfNull(adapter);
        ArgumentNullException.ThrowIfNull(directory);
        SharePointAdapter sharePointAdapter = adapter as SharePointAdapter ?? throw new ArgumentException("The adapter is not a SharePoint adapter.", nameof(adapter));

        if(directory is not SharePointDirectory sharePointDirectory || !ReferenceEquals(sharePointAdapter, sharePointDirectory._Adapter))
        {
            throw new ArgumentException("The directory does not belong to the SharePoint adapter.", nameof(directory));
        }

        SharePointAttachConfig config = new(sharePointAdapter) { InitialPath = directory.Path };
        return config;
    }


    /// <inheritdoc />
    public void PrintHelp(TextWriter? output = null)
    {
        output ??= Console.Out;
        output.WriteLine("Attaches a SharePoint Online document library through Microsoft Graph.");
        output.WriteLine();
        output.WriteLine("Usage: attach sp <site-url|host:/site-path> [options] [as <name>]");
        output.WriteLine("       attach sp --site-id <graph-site-id> [options] [as <name>]");
        output.WriteLine("       attach sp --drive <graph-drive-id> [options] [as <name>]");
        output.WriteLine();
        output.WriteLine("Target:");
        output.WriteLine("      --library NAME          Selects a named library instead of the site's default library.");
        output.WriteLine("      --path PATH             Opens PATH after attaching; defaults to '/'.");
        output.WriteLine();
        output.WriteLine("Authentication (interactive browser is the default):");
        output.WriteLine("  -a, --login, --interactive  Uses interactive browser authentication.");
        output.WriteLine("      --device-code           Uses device-code authentication.");
        output.WriteLine("      --client-secret         Uses a client secret and asks for it without echo.");
        output.WriteLine("      --secret VALUE          Uses the supplied client secret.");
        output.WriteLine("      --certificate FILE      Uses a PKCS#12/PFX client certificate.");
        output.WriteLine("      --certificate-password VALUE");
        output.WriteLine("      --managed-identity      Uses an Azure managed identity.");
        output.WriteLine("      --default-credential    Uses DefaultAzureCredential.");
        output.WriteLine("      --tenant ID             Microsoft Entra tenant ID or name.");
        output.WriteLine("      --client ID             Application client ID.");
        output.WriteLine("      --redirect URI          Interactive redirect URI; defaults to http://localhost.");
        output.WriteLine("      --managed-client-id ID  User-assigned managed-identity client ID.");
        output.WriteLine("      --scope VALUE           Graph scope; may be specified more than once.");
        output.WriteLine();
        output.WriteLine("Advanced:");
        output.WriteLine("      --authority URL         Microsoft Entra authority host for a sovereign cloud.");
        output.WriteLine("      --graph-url URL         Microsoft Graph service root for a sovereign cloud.");
        output.WriteLine("      --simple-limit BYTES    Maximum size uploaded with one PUT.");
        output.WriteLine("      --slice-size BYTES      Upload fragment size; a multiple of 327680 and below 60 MiB.");
        output.WriteLine("      --upload-retries COUNT  Retries per transient upload-fragment failure.");
        output.WriteLine();
        output.WriteLine("Examples:");
        output.WriteLine("  attach sp https://tenant.sharepoint.com/sites/project --tenant TENANT --client APP as project");
        output.WriteLine("  attach sp tenant.sharepoint.com:/sites/project --library Documents --device-code --tenant TENANT --client APP");
        output.WriteLine("  attach sp --drive DRIVE-ID --client-secret --tenant TENANT --client APP as unattended");
        output.WriteLine("  attach sp --site-id SITE-ID --default-credential --path /reports");
        output.WriteLine();
        output.WriteLine("For client-secret and certificate authentication, the Entra application needs application permissions");
        output.WriteLine("and administrator consent. Saved unencrypted configurations can contain credentials in plain text.");
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // [class] _Options                                                                                                 //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Internal class for storing parsed command-line options.</summary>
    private sealed class _Options
    {
        //////////////////////////////////////////////////////////////////////////////////////////////////////////////////
        // public properties                                                                                            //
        //////////////////////////////////////////////////////////////////////////////////////////////////////////////////

        /// <summary>Gets or sets the SharePoint target URL, site path, or site/drive ID.</summary>
        public string? Target
        {
            get; set;
        }


        /// <summary>Gets or sets the SharePoint drive ID.</summary>
        public string? DriveId
        {
            get; set;
        }


        /// <summary>Gets or sets the SharePoint site ID.</summary>
        public string? SiteId
        {
            get; set;
        }


        /// <summary>Gets or sets the SharePoint library name.</summary>
        public string? LibraryName
        {
            get; set;
        }


        /// <summary>Gets or sets the SharePoint authentication mode.</summary>
        public SharePointAuthenticationMode AuthenticationMode
        {
            get; set;
        } = SharePointAuthenticationMode.INTERACTIVE_BROWSER;


        /// <summary>Gets or sets whether the authentication mode was specified.</summary>
        public bool AuthenticationSpecified
        {
            get; set;
        }


        /// <summary>Gets or sets the Microsoft Entra tenant ID.</summary>
        public string? TenantId
        {
            get; set;
        }


        /// <summary>Gets or sets the Microsoft Entra application client ID.</summary>
        public string? ClientId
        {
            get; set;
        }


        /// <summary>Gets or sets the Microsoft Entra application client secret.</summary>
        public string? ClientSecret
        {
            get; set;
        }


        /// <summary>Gets or sets the redirect URI for interactive authentication.</summary>
        public string? RedirectUri
        {
            get; set;
        } = "http://localhost";


        /// <summary>Gets or sets the path to a PKCS#12/PFX client certificate.</summary>
        public string? CertificatePath
        {
            get; set;
        }


        /// <summary>Gets or sets the password for a PKCS#12/PFX client certificate.</summary>
        public string? CertificatePassword
        {
            get; set;
        }


        /// <summary>Gets or sets the user-assigned managed-identity client ID.</summary>
        public string? ManagedIdentityClientId
        {
            get; set;
        }


        /// <summary>Gets the list of Microsoft Graph scopes.</summary>
        public List<string> Scopes
        {
            get;
        } = new();


        /// <summary>Gets or sets the Microsoft Entra authority host.</summary>
        public string? AuthorityHost
        {
            get; set;
        }


        /// <summary>Gets or sets the Microsoft Graph service root URL.</summary>
        public string? GraphBaseUrl
        {
            get; set;
        }


        /// <summary>Gets or sets the initial path within the SharePoint library.</summary>
        public string InitialPath
        {
            get; set;
        } = "/";


        /// <summary>Gets or sets the maximum size for simple uploads.</summary>
        public long SimpleUploadLimit
        {
            get; set;
        } = SharePointAdapterOptions.DEFAULT_SIMPLE_UPLOAD_LIMIT;


        /// <summary>Gets or sets the upload slice size for large uploads.</summary>
        public int UploadSliceSize
        {
            get; set;
        } = SharePointAdapterOptions.DEFAULT_UPLOAD_SLICE_SIZE;


        /// <summary>Gets or sets the maximum number of retries for upload fragments.</summary>
        public int MaxUploadRetries
        {
            get; set;
        } = 3;


        /// <summary>Gets or sets whether the target was specified.</summary>
        public bool TargetSpecified
        {
            get; set;
        }


        /// <summary>Gets or sets whether the library was specified.</summary>
        public bool LibrarySpecified
        {
            get; set;
        }


        /// <summary>Gets or sets whether the tenant ID was specified.</summary>
        public bool TenantSpecified
        {
            get; set;
        }


        /// <summary>Gets or sets whether the client ID was specified.</summary>
        public bool ClientSpecified
        {
            get; set;
        }


        /// <summary>Gets or sets whether the redirect URI was specified.</summary>
        public bool RedirectSpecified
        {
            get; set;
        }


        /// <summary>Gets or sets whether the certificate password was specified.</summary>
        public bool CertificatePasswordSpecified
        {
            get; set;
        }


        /// <summary>Gets or sets whether the managed-identity client ID was specified.</summary>
        public bool ManagedClientSpecified
        {
            get; set;
        }


        /// <summary>Gets or sets whether the authority host was specified.</summary>
        public bool AuthoritySpecified
        {
            get; set;
        }


        /// <summary>Gets or sets whether the Microsoft Graph service root URL was specified.</summary>
        public bool GraphUrlSpecified
        {
            get; set;
        }


        /// <summary>Gets or sets whether the initial path was specified.</summary>
        public bool InitialPathSpecified
        {
            get; set;
        }


        /// <summary>Gets or sets whether the simple upload limit was specified.</summary>
        public bool SimpleLimitSpecified
        {
            get; set;
        }


        /// <summary>Gets or sets whether the upload slice size was specified.</summary>
        public bool SliceSizeSpecified
        {
            get; set;
        }


        /// <summary>Gets or sets whether the maximum number of retries for upload fragments was specified.</summary>
        public bool RetriesSpecified
        {
            get; set;
        }
    }
}
