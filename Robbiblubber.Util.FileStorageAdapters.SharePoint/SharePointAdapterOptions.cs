namespace Robbiblubber.Util.FileStorageAdapters.SharePoint;



/// <summary>This class contains transfer and endpoint options for a SharePoint adapter.</summary>
public sealed class SharePointAdapterOptions
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // public constants                                                                                                 //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>The maximum documented size of a simple Microsoft Graph file upload.</summary>
    public const long DEFAULT_SIMPLE_UPLOAD_LIMIT = 250000000L;

    /// <summary>The default upload fragment size.</summary>
    public const int DEFAULT_UPLOAD_SLICE_SIZE = 10 * 320 * 1024;



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // public properties                                                                                                //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Gets or initializes the maximum stream size uploaded with a single PUT.</summary>
    public long SimpleUploadLimit
    {
        get; init;
    } = DEFAULT_SIMPLE_UPLOAD_LIMIT;


    /// <summary>Gets or initializes the fragment size for upload sessions. It must be a multiple of 320 KiB.</summary>
    public int UploadSliceSize
    {
        get; init;
    } = DEFAULT_UPLOAD_SLICE_SIZE;


    /// <summary>Gets or initializes how often a transient upload-fragment failure is retried.</summary>
    public int MaxUploadRetries
    {
        get; init;
    } = 3;


    /// <summary>Gets or initializes the Microsoft Graph service root URL.</summary>
    public string? GraphBaseUrl
    {
        get; init;
    }
}
