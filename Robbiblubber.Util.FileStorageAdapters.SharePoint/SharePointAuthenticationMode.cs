namespace Robbiblubber.Util.FileStorageAdapters.SharePoint;



/// <summary>Specifies the authentication flow used by a SharePoint adapter.</summary>
public enum SharePointAuthenticationMode
{
    /// <summary>Authenticates a user in the system browser.</summary>
    INTERACTIVE_BROWSER,
    /// <summary>Authenticates a user with a device code.</summary>
    DEVICE_CODE,
    /// <summary>Authenticates an application with a client secret.</summary>
    CLIENT_SECRET,
    /// <summary>Authenticates an application with an X.509 certificate.</summary>
    CLIENT_CERTIFICATE,
    /// <summary>Uses an Azure managed identity.</summary>
    MANAGED_IDENTITY,
    /// <summary>Uses the Azure Identity default credential chain.</summary>
    DEFAULT_AZURE_CREDENTIALS
}
