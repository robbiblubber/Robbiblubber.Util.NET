namespace Robbiblubber.Util.FileStorageAdapters.Ssh;

using System.Text;



/// <summary>Contains connection and transfer options for an SFTP adapter.</summary>
public sealed class SftpAdapterOptions
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // public properties                                                                                                //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Gets or initializes the timeout for establishing the SSH connection.</summary>
    public TimeSpan? ConnectTimeout
    {
        get; init;
    }


    /// <summary>Gets or initializes the timeout for an individual SFTP operation.</summary>
    public TimeSpan? OperationTimeout
    {
        get; init;
    }


    /// <summary>Gets or initializes the interval at which SSH keep-alive messages are sent.</summary>
    public TimeSpan? KeepAliveInterval
    {
        get; init;
    }


    /// <summary>Gets or initializes the maximum SFTP read/write request payload size.</summary>
    public uint? BufferSize
    {
        get; init;
    }


    /// <summary>Gets or initializes the local path of a private key used for authentication.</summary>
    public string? PrivateKeyPath
    {
        get; init;
    }


    /// <summary>Gets or initializes the optional passphrase of the private key.</summary>
    public string? PrivateKeyPassphrase
    {
        get; init;
    }


    /// <summary>Gets or initializes the expected SHA-256 host-key fingerprint.</summary>
    public string? HostKeyFingerprint
    {
        get; init;
    }


    /// <summary>Gets or initializes the encoding used by the SSH connection for remote paths.</summary>
    public Encoding Encoding
    {
        get; init;
    } = new UTF8Encoding(false, true);
}
