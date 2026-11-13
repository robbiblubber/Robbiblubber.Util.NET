namespace Robbiblubber.Util.FileStorageAdapters;



/// <summary>Specifies whether an attacher supports or requires standard username/password authentication.</summary>
public enum AttachmentAuthentication
{
    /// <summary>The attacher does not support standard username/password authentication.</summary>
    NONE,

    /// <summary>Authentication is supported but an unauthenticated or anonymous attachment is also possible.</summary>
    OPTIONAL,

    /// <summary>Authentication is required.</summary>
    REQUIRED
}
