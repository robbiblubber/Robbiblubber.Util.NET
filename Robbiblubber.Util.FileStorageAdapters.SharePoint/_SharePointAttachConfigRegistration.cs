namespace Robbiblubber.Util.FileStorageAdapters.SharePoint;

using System.Runtime.CompilerServices;



/// <summary>Registers the SharePoint attachment configuration type.</summary>
internal static class _SharePointAttachConfigRegistration
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // public static methods                                                                                            //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    #pragma warning disable CA2255
    /// <summary>Registers the SharePoint attachment configuration type.</summary>
    [ModuleInitializer]
    public static void Register()
    {
        AttachConfig.Register<SharePointAttachConfig>("sp", data => new SharePointAttachConfig(data));
    }
    #pragma warning restore CA2255
}
