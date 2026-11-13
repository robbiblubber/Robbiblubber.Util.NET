namespace Robbiblubber.Util.FileStorageAdapters.Ssh;



/// <summary>Contains metadata returned for a remote SSH file-system element.</summary>
internal readonly struct _SshElementInfo
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // constructors                                                                                                     //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Creates a new instance of this class.</summary>
    /// <param name="name">The name of the element.</param>
    /// <param name="path">The path of the element.</param>
    /// <param name="isDirectory">Whether the element is a directory.</param>
    /// <param name="isLink">Whether the element is a symbolic link.</param>
    /// <param name="size">The size of the element in bytes.</param>
    /// <param name="createdAt">The creation time of the element.</param>
    /// <param name="modifiedAt">The last modification time of the element.</param>
    public _SshElementInfo(string name, string path, bool isDirectory, bool isLink, long size, DateTimeOffset? createdAt, DateTimeOffset? modifiedAt)
    {
        Name = name;
        Path = path;
        IsDirectory = isDirectory;
        IsLink = isLink;
        Size = size;
        CreatedAt = createdAt;
        ModifiedAt = modifiedAt;
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // public properties                                                                                                //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Gets the name of the element.</summary>
    public string Name
    {
        get;
    }


    /// <summary>Gets the path of the element.</summary>
    public string Path
    {
        get;
    }

    /// <summary>Gets a value indicating whether the element is a directory.</summary>
    public bool IsDirectory
    {
        get;
    }

    /// <summary>Gets a value indicating whether the element is a symbolic link.</summary>
    public bool IsLink
    {
        get;
    }

    /// <summary>Gets the size of the element in bytes.</summary>
    public long Size
    {
        get;
    }

    /// <summary>Gets the creation time of the element.</summary>
    public DateTimeOffset? CreatedAt
    {
        get;
    }

    /// <summary>Gets the last modification time of the element.</summary>
    public DateTimeOffset? ModifiedAt
    {
        get;
    }
}
