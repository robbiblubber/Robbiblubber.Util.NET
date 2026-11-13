namespace Robbiblubber.Util.FileStorageAdapters.SharePoint;



/// <summary>This struct contains metadata for a SharePoint drive item.</summary>
internal readonly struct _SharePointElementInfo
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // constructors                                                                                                     //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Creates a new instance of this struct.</summary>
    /// <param name="id">The unique identifier of the SharePoint element.</param>
    /// <param name="name">The name of the SharePoint element.</param>
    /// <param name="path">The path of the SharePoint element.</param>
    /// <param name="isDirectory">Indicates whether the element is a directory.</param>
    /// <param name="size">The size of the element in bytes.</param>
    /// <param name="createdAt">The creation timestamp of the element.</param>
    /// <param name="modifiedAt">The last modification timestamp of the element.</param>
    /// <param name="contentType">The content type of the element.</param>
    /// <param name="eTag">The ETag of the element.</param>
    public _SharePointElementInfo(string id, string name, string path, bool isDirectory, long size, DateTimeOffset? createdAt, DateTimeOffset? modifiedAt, string? contentType, string? eTag)
    {
        Id = id;
        Name = name;
        Path = path;
        IsDirectory = isDirectory;
        Size = size;
        CreatedAt = createdAt;
        ModifiedAt = modifiedAt;
        ContentType = contentType;
        ETag = eTag;
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // public properties                                                                                                //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Gets the unique identifier of the SharePoint element.</summary>
    public string Id
    {
        get;
    }


    /// <summary>Gets the name of the SharePoint element.</summary>
    public string Name
    {
        get;
    }


    /// <summary>Gets the path of the SharePoint element.</summary>
    public string Path
    {
        get;
    }


    /// <summary>Gets a value indicating whether the element is a directory.</summary>
    public bool IsDirectory
    {
        get;
    }


    /// <summary>Gets the size of the element in bytes.</summary>
    public long Size
    {
        get;
    }


    /// <summary>Gets the creation timestamp of the element.</summary>
    public DateTimeOffset? CreatedAt
    {
        get;
    }


    /// <summary>Gets the last modification timestamp of the element.</summary>
    public DateTimeOffset? ModifiedAt
    {
        get;
    }

    /// <summary>Gets the content type of the element.</summary>
    public string? ContentType
    {
        get;
    }

    /// <summary>Gets the ETag of the element.</summary>
    public string? ETag
    {
        get;
    }
}
