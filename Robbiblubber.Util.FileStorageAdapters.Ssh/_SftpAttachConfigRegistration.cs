namespace Robbiblubber.Util.FileStorageAdapters.Ssh;

using System.Runtime.CompilerServices;



/// <summary>Registers the SFTP attachment configuration type.</summary>
internal static class _SftpAttachConfigRegistration
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // public static methods                                                                                            //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    #pragma warning disable CA2255
    /// <summary>Registers the SFTP attachment configuration type.</summary>
    [ModuleInitializer]
    public static void Register()
    {
        AttachConfig.Register<SftpAttachConfig>("sftp", data => new SftpAttachConfig(data));
    }
    #pragma warning restore CA2255
}
