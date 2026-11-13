namespace Robbiblubber.Util.FileStorageAdapters.LocalFileSystem;

using System.Runtime.CompilerServices;



/// <summary>Registers the local file-system attachment configuration type.</summary>
internal static class _LfsAttachConfigRegistration
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // public static methods                                                                                            //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    #pragma warning disable CA2255
    /// <summary>Registers the configuration factory when this adapter module is loaded.</summary>
    [ModuleInitializer]
    public static void Register()
    {
        AttachConfig.Register<LfsAttachConfig>("lfs", data => new LfsAttachConfig(data));
    }
    #pragma warning restore CA2255
}
