namespace Robbiblubber.Util.FileStorageAdapters;

using System.Text.Json.Nodes;



/// <summary>This class provides configuration for file storage adapters.</summary>
public abstract class AttachConfig
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // public constants                                                                                                 //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>The JSON property containing the adapter key.</summary>
    public const string ADAPTER_PROPERTY_NAME = "adapter";



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // private types                                                                                                    //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Describes a registered attachment configuration factory.</summary>
    private sealed class _ConfigFactory
    {
        //////////////////////////////////////////////////////////////////////////////////////////////////////////////////
        // public properties                                                                                            //
        //////////////////////////////////////////////////////////////////////////////////////////////////////////////////

        /// <summary>The registered configuration type.</summary>
        public required Type ConfigType
        {
            get; init;
        }


        /// <summary>The factory that creates a configuration from JSON.</summary>
        public required Func<JsonObject, AttachConfig> Open
        {
            get; init;
        }
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // private static members                                                                                           //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Synchronizes access to the registered configuration factories.</summary>
    private static readonly object _FactorySync = new();

    /// <summary>The registered configuration factories indexed by adapter key.</summary>
    private static readonly Dictionary<string, _ConfigFactory> _Factories = new(StringComparer.OrdinalIgnoreCase);



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // constructors                                                                                                     //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Creates a new instance of this class.</summary>
    protected AttachConfig()
    {}


    /// <summary>Creates a new instance of this class.</summary>
    /// <param name="data">The JSON data used to initialize the configuration.</param>
    public AttachConfig(JsonObject data)
    {
        ArgumentNullException.ThrowIfNull(data);
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // public static methods                                                                                            //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Gets the adapter key stored in a serialized attachment configuration.</summary>
    /// <param name="data">The serialized attachment configuration.</param>
    /// <returns>The adapter key.</returns>
    public static string GetAdapterKey(JsonObject data)
    {
        ArgumentNullException.ThrowIfNull(data);

        string? key;
        try
        {
            key = data[ADAPTER_PROPERTY_NAME]?.GetValue<string>();
        }
        catch(Exception ex) when(ex is InvalidOperationException or FormatException)
        {
            throw new FormatException($"Property '{ADAPTER_PROPERTY_NAME}' has an invalid value.", ex);
        }
        if(string.IsNullOrWhiteSpace(key))
        {
            throw new FormatException($"The attachment configuration does not contain a valid '{ADAPTER_PROPERTY_NAME}' property.");
        }

        return key;
    }


    /// <summary>Registers a concrete attachment configuration type.</summary>
    /// <typeparam name="TConfig">The concrete configuration type.</typeparam>
    /// <param name="adapterKey">The adapter key stored in serialized configurations.</param>
    /// <param name="factory">The factory used to open a serialized configuration.</param>
    /// <remarks>Repeated registration of the same key and configuration type is ignored.</remarks>
    public static void Register<TConfig>(string adapterKey, Func<JsonObject, TConfig> factory) where TConfig: AttachConfig
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(adapterKey);
        ArgumentNullException.ThrowIfNull(factory);

        string key = adapterKey.Trim();
        lock(_FactorySync)
        {
            if(_Factories.TryGetValue(key, out _ConfigFactory? registered))
            {
                if(registered.ConfigType != typeof(TConfig))
                {
                    throw new InvalidOperationException($"Adapter key '{key}' is already registered for attachment configuration type '{registered.ConfigType.FullName}'.");
                }

                return;
            }

            _Factories.Add(key, new _ConfigFactory
            {
                ConfigType = typeof(TConfig),
                Open = data => factory(data)
            });
        }
    }


    /// <summary>Opens a serialized attachment configuration using its adapter discriminator.</summary>
    /// <param name="data">The serialized attachment configuration.</param>
    /// <returns>The corresponding concrete attachment configuration.</returns>
    public static AttachConfig Open(JsonObject data)
    {
        string adapterKey = GetAdapterKey(data);
        _ConfigFactory factory;

        lock(_FactorySync)
        {
            if(!_Factories.TryGetValue(adapterKey, out _ConfigFactory? registered))
            {
                throw new NotSupportedException($"No attachment configuration type is registered for adapter '{adapterKey}'. Ensure that the corresponding adapter assembly is loaded.");
            }

            factory = registered;
        }

        AttachConfig config = factory.Open(data) ?? throw new InvalidOperationException($"The attachment configuration factory for adapter '{adapterKey}' returned null.");

        if(!string.Equals(adapterKey, config.AdapterKey, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException($"The attachment configuration factory for adapter '{adapterKey}' returned a configuration for adapter '{config.AdapterKey}'.");
        }

        return config;
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // public properties                                                                                                //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Gets the key of the adapter represented by this configuration.</summary>
    public abstract string AdapterKey
    {
        get;
    }


    /// <summary>Gets or sets the directory opened when the adapter is attached.</summary>
    public abstract string InitialPath
    {
        get; set;
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // public methods                                                                                                   //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Creates an adapter from this configuration.</summary>
    /// <returns>The created adapter.</returns>
    public abstract IAdapter CreateAdapter();


    /// <summary>Serializes this configuration to a JSON object.</summary>
    /// <returns>The serialized configuration.</returns>
    public abstract JsonObject Serialize();
}
