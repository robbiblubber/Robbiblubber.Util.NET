namespace Robbiblubber.Util.FileStorageAdapters;



/// <summary>Attachers that support persisted attachment configurations implement this interface.</summary>
public interface IConfigurableAttacher: IAttacher
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // public methods                                                                                                   //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Creates a configuration from an attached adapter and its current directory.</summary>
    /// <param name="adapter">The attached adapter.</param>
    /// <param name="directory">The directory to open when the configuration is loaded.</param>
    /// <returns>The created configuration.</returns>
    public AttachConfig CreateConfig(IAdapter adapter, IDirectory directory);
}
