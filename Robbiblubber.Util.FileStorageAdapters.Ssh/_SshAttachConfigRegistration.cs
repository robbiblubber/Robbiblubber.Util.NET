namespace Robbiblubber.Util.FileStorageAdapters.Ssh;

using System.Runtime.CompilerServices;



/// <summary>Registers the SSH attachment configuration type.</summary>
internal static class _SshAttachConfigRegistration
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // public static methods                                                                                            //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    #pragma warning disable CA2255
    /// <summary>Registers the SSH attachment configuration type.</summary>
    [ModuleInitializer]
    public static void Register()
    {
        AttachConfig.Register<SshAttachConfig>("ssh", data => new SshAttachConfig(data));
    }
    #pragma warning restore CA2255
}
