namespace Robbiblubber.Util.FileStorageAdapters.Ftp;

using System.Runtime.CompilerServices;



/// <summary>Registers the FTP attachment configuration type.</summary>
internal static class _FtpAttachConfigRegistration
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // public static methods                                                                                            //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    #pragma warning disable CA2255
    /// <summary>Registers the FTP attachment configuration type.</summary>
    [ModuleInitializer]
    public static void Register()
    {
        AttachConfig.Register<FtpAttachConfig>("ftp", data => new FtpAttachConfig(data));
    }
    #pragma warning restore CA2255
}
