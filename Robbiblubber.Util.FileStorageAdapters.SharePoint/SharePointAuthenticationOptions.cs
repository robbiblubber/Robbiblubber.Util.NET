namespace Robbiblubber.Util.FileStorageAdapters.SharePoint;

using Azure.Identity;



/// <summary>Contains authentication settings for a SharePoint adapter.</summary>
public sealed class SharePointAuthenticationOptions
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // public constants                                                                                                 //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>The default Microsoft Graph scope.</summary>
    public const string DEFAULT_SCOPE = "https://graph.microsoft.com/.default";



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // public properties                                                                                                //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Gets or initializes the authentication flow.</summary>
    public SharePointAuthenticationMode Mode
    {
        get; init;
    } = SharePointAuthenticationMode.INTERACTIVE_BROWSER;


    /// <summary>Gets or initializes the Microsoft Entra tenant ID or tenant name.</summary>
    public string? TenantId
    {
        get; init;
    }


    /// <summary>Gets or initializes the application client ID.</summary>
    public string? ClientId
    {
        get; init;
    }


    /// <summary>Gets or initializes the application client secret.</summary>
    public string? ClientSecret
    {
        get; init;
    }


    /// <summary>Gets or initializes the interactive-browser redirect URI.</summary>
    public string? RedirectUri
    {
        get; init;
    } = "http://localhost";


    /// <summary>Gets or initializes a PKCS#12/PFX client-certificate path.</summary>
    public string? CertificatePath
    {
        get; init;
    }


    /// <summary>Gets or initializes the optional client-certificate password.</summary>
    public string? CertificatePassword
    {
        get; init;
    }


    /// <summary>Gets or initializes the optional user-assigned managed-identity client ID.</summary>
    public string? ManagedIdentityClientId
    {
        get; init;
    }


    /// <summary>Gets or initializes the OAuth scopes requested for Microsoft Graph.</summary>
    public IReadOnlyList<string> Scopes
    {
        get; init;
    } = new[] { DEFAULT_SCOPE };


    /// <summary>Gets or initializes the optional Microsoft Entra authority host.</summary>
    public string? AuthorityHost
    {
        get; init;
    }


    /// <summary>Gets or initializes the callback used to display device-code instructions.</summary>
    public Func<DeviceCodeInfo, CancellationToken, Task>? DeviceCodeCallback
    {
        get; init;
    }
}
