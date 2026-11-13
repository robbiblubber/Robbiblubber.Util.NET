namespace Robbiblubber.Util.FileStorageAdapters.Ssh;



/// <summary>Contains metadata for an SFTP element.</summary>
internal readonly struct _SftpElementInfo
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // constructors                                                                                                     //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Creates a new instance of this struct.</summary>
    /// <param name="name">The name of the element.</param>
    /// <param name="path">The path of the element.</param>
    /// <param name="isDirectory">A value indicating whether the element is a directory.</param>
    /// <param name="isLink">A value indicating whether the element is a symbolic link.</param>
    /// <param name="size">The size of the element in bytes.</param>
    /// <param name="modifiedAt">The date and time the element was last modified.</param>
    public _SftpElementInfo(string name, string path, bool isDirectory, bool isLink, long size, DateTimeOffset? modifiedAt)
    {
        Name = name;
        Path = path;
        IsDirectory = isDirectory;
        IsLink = isLink;
        Size = size;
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


    /// <summary>Gets the date and time the element was last modified.</summary>
    public DateTimeOffset? ModifiedAt
    {
        get;
    }
}
