namespace Robbiblubber.Util.FileStorageAdapters.Shell;



/// <summary>Represents an attached file system.</summary>
public sealed class Attachment
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // constructors                                                                                                     //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Creates a new instance of this class.</summary>
    /// <param name="name">The attachment name.</param>
    /// <param name="attacher">The attacher used to create the attachment.</param>
    /// <param name="adapter">The adapter owned by the attachment.</param>
    /// <param name="entryDirectory">The initial directory of the attachment.</param>
    internal Attachment(string name, IAttacher attacher, IAdapter adapter, IDirectory entryDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(attacher);
        ArgumentNullException.ThrowIfNull(adapter);
        ArgumentNullException.ThrowIfNull(entryDirectory);

        Name = name;
        Attacher = attacher;
        Adapter = adapter;
        EntryDirectory = entryDirectory;
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // public properties                                                                                                //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Gets the attachment name used in shell paths.</summary>
    public string Name
    {
        get;
    }


    /// <summary>Gets the attacher used to create the attachment.</summary>
    public IAttacher Attacher
    {
        get;
    }


    /// <summary>Gets the adapter owned by this attachment.</summary>
    public IAdapter Adapter
    {
        get;
    }


    /// <summary>Gets the adapter key.</summary>
    public string AdapterKey
    {
        get { return Attacher.Key; }
    }


    /// <summary>Gets the initial directory of the attachment.</summary>
    public IDirectory EntryDirectory
    {
        get;
    }
}
