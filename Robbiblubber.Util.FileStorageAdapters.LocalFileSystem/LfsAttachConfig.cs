namespace Robbiblubber.Util.FileStorageAdapters.LocalFileSystem;

using System.Text.Json.Nodes;



/// <summary>This class provides a serializable local file-system attachment configuration.</summary>
public sealed class LfsAttachConfig: AttachConfig
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // public constants                                                                                                 //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>The current serialized local file-system configuration format version.</summary>
    public const int CURRENT_FORMAT_VERSION = 1;



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // constructors                                                                                                     //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Creates a new local file-system attachment configuration.</summary>
    /// <param name="initialPath">The directory opened when the adapter is attached.</param>
    public LfsAttachConfig(string initialPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(initialPath);
        InitialPath = initialPath;
    }


    /// <summary>Creates a configuration from its JSON representation.</summary>
    /// <param name="data">The serialized local file-system attachment configuration.</param>
    public LfsAttachConfig(JsonObject data): base(data)
    {
        if(!string.Equals(GetAdapterKey(data), "lfs", StringComparison.OrdinalIgnoreCase))
        {
            throw new FormatException("The attachment configuration is not a local file-system configuration.");
        }

        int formatVersion;
        try
        {
            formatVersion = data["formatVersion"]?.GetValue<int>() ?? CURRENT_FORMAT_VERSION;
        }
        catch(Exception ex) when(ex is InvalidOperationException or FormatException) { throw new FormatException("Property 'formatVersion' has an invalid value.", ex); }

        if(formatVersion != CURRENT_FORMAT_VERSION) { throw new FormatException($"Unsupported local file-system attachment configuration format version '{formatVersion}'."); }

        try
        {
            InitialPath = data["initialPath"]?.GetValue<string>() ?? string.Empty;
        }
        catch(Exception ex) when(ex is InvalidOperationException or FormatException) { throw new FormatException("Property 'initialPath' has an invalid value.", ex); }

        if(string.IsNullOrWhiteSpace(InitialPath)) { throw new FormatException("Property 'initialPath' must contain a value."); }
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // [override] AttachConfig                                                                                          //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <inheritdoc />
    public override string AdapterKey
    {
        get { return "lfs"; }
    }


    /// <inheritdoc />
    public override string InitialPath
    {
        get; set;
    } = string.Empty;


    /// <inheritdoc />
    public override LfsAdapter CreateAdapter()
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(InitialPath);
        return new LfsAdapter();
    }


    /// <inheritdoc />
    public override JsonObject Serialize()
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(InitialPath);

        return new JsonObject { [ADAPTER_PROPERTY_NAME] = AdapterKey, ["formatVersion"] = CURRENT_FORMAT_VERSION, ["initialPath"] = InitialPath };
    }
}
