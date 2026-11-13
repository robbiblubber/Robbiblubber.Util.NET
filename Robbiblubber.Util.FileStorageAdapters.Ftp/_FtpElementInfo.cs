namespace Robbiblubber.Util.FileStorageAdapters.Ftp;



/// <summary>Contains provider metadata for an FTP element.</summary>
internal readonly struct _FtpElementInfo
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // constructors                                                                                                     //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Creates a new instance of this class.</summary>
    /// <param name="name">The name of the FTP element.</param>
    /// <param name="path">The path of the FTP element.</param>
    /// <param name="isDirectory">Whether the FTP element is a directory.</param>
    /// <param name="isLink">Whether the FTP element is a link.</param>
    /// <param name="size">The size of the FTP element.</param>
    /// <param name="createdAt">The creation date of the FTP element.</param>
    /// <param name="modifiedAt">The last modified date of the FTP element.</param>
    public _FtpElementInfo(string name, string path, bool isDirectory, bool isLink, long size, DateTimeOffset? createdAt, DateTimeOffset? modifiedAt)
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
    // public static properties                                                                                         //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Metadata for the FTP root directory.</summary>
    public static _FtpElementInfo Root
    {
        get { return new _FtpElementInfo("/", "/", true, false, 0, null, null); }
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // public properties                                                                                                //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Gets the name of the FTP element.</summary>
    public string Name
    {
        get;
    }


    /// <summary>Gets the path of the FTP element.</summary>
    public string Path
    {
        get;
    }


    /// <summary>Gets whether the FTP element is a directory.</summary>
    public bool IsDirectory
    {
        get;
    }


    /// <summary>Gets whether the FTP element is a link.</summary>
    public bool IsLink
    {
        get;
    }


    /// <summary>Gets the size of the FTP element.</summary>
    public long Size
    {
        get;
    }


    /// <summary>Gets the creation date of the FTP element.</summary>
    public DateTimeOffset? CreatedAt
    {
        get;
    }


    /// <summary>Gets the last modified date of the FTP element.</summary>
    public DateTimeOffset? ModifiedAt
    {
        get;
    }
}
