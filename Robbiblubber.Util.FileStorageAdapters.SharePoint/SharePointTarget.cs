namespace Robbiblubber.Util.FileStorageAdapters.SharePoint;



/// <summary>Describes the SharePoint document library exposed by an adapter.</summary>
public sealed class SharePointTarget
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // public static methods                                                                                            //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Creates a target from a SharePoint site URL.</summary>
    /// <param name="siteUrl">The absolute URL of the SharePoint site.</param>
    /// <param name="libraryName">The document-library name, or null to use the default library.</param>
    /// <returns>The SharePoint target settings.</returns>
    public static SharePointTarget FromSiteUrl(string siteUrl, string? libraryName = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(siteUrl);
        return new SharePointTarget { SiteUrl = siteUrl, LibraryName = libraryName };
    }


    /// <summary>Creates a target from a Graph site ID.</summary>
    /// <param name="siteId">The Microsoft Graph site ID.</param>
    /// <param name="libraryName">The document-library name, or null to use the default library.</param>
    /// <returns>The SharePoint target settings.</returns>
    public static SharePointTarget FromSiteId(string siteId, string? libraryName = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(siteId);
        return new SharePointTarget { SiteId = siteId, LibraryName = libraryName };
    }


    /// <summary>Creates a target from a Graph drive ID.</summary>
    /// <param name="driveId">The Microsoft Graph drive ID.</param>
    /// <returns>The SharePoint target settings.</returns>
    public static SharePointTarget FromDriveId(string driveId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(driveId);
        return new SharePointTarget { DriveId = driveId };
    }


    /// <summary>Creates a target from a SharePoint host name and server-relative site path.</summary>
    /// <param name="hostName">The SharePoint host name.</param>
    /// <param name="sitePath">The server-relative site path.</param>
    /// <param name="libraryName">The document-library name, or null to use the default library.</param>
    /// <returns>The SharePoint target settings.</returns>
    public static SharePointTarget FromSitePath(string hostName, string sitePath, string? libraryName = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(hostName);
        ArgumentException.ThrowIfNullOrWhiteSpace(sitePath);
        return new SharePointTarget { HostName = hostName, SitePath = sitePath, LibraryName = libraryName };
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // public properties                                                                                                //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Gets or initializes an existing Microsoft Graph drive ID.</summary>
    public string? DriveId
    {
        get; init;
    }


    /// <summary>Gets or initializes an existing Microsoft Graph site ID.</summary>
    public string? SiteId
    {
        get; init;
    }


    /// <summary>Gets or initializes the absolute URL of a SharePoint site.</summary>
    public string? SiteUrl
    {
        get; init;
    }


    /// <summary>Gets or initializes a SharePoint host name.</summary>
    public string? HostName
    {
        get; init;
    }


    /// <summary>Gets or initializes the server-relative path of a SharePoint site.</summary>
    public string? SitePath
    {
        get; init;
    }


    /// <summary>Gets or initializes the optional document-library name. The default library is used when omitted.</summary>
    public string? LibraryName
    {
        get; init;
    }
}
