namespace Robbiblubber.Util.FileStorageAdapters.Ftp;



/// <summary>Contains connection options for an FTP adapter.</summary>
public sealed class FtpAdapterOptions
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // public properties                                                                                                //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Gets or initializes how the FTP connection is secured.</summary>
    public FtpSecurity Security
    {
        get; init;
    } = FtpSecurity.NONE;


    /// <summary>Gets or initializes how FTP data connections are established.</summary>
    public FtpDataConnectionMode DataConnectionMode
    {
        get; init;
    } = FtpDataConnectionMode.PASSIVE;


    /// <summary>Gets or initializes the allowed IP protocol versions.</summary>
    public FtpInternetProtocol InternetProtocol
    {
        get; init;
    } = FtpInternetProtocol.ANY;


    /// <summary>Gets or initializes the timeout for establishing the FTP control connection.</summary>
    public TimeSpan? ConnectTimeout
    {
        get; init;
    }


    /// <summary>Gets or initializes the timeout for reading from the FTP control connection.</summary>
    public TimeSpan? ReadTimeout
    {
        get; init;
    }


    /// <summary>Gets or initializes the timeout for writing to the FTP control connection.</summary>
    public TimeSpan? WriteTimeout
    {
        get; init;
    }


    /// <summary>Gets or initializes the timeout for establishing an FTP data connection.</summary>
    public TimeSpan? DataConnectionConnectTimeout
    {
        get; init;
    }


    /// <summary>Gets or initializes the timeout for reading from an FTP data connection.</summary>
    public TimeSpan? DataConnectionReadTimeout
    {
        get; init;
    }


    /// <summary>Gets or initializes the timeout for writing to an FTP data connection.</summary>
    public TimeSpan? DataConnectionWriteTimeout
    {
        get; init;
    }


    /// <summary>Gets or initializes whether TCP keep-alive is enabled.</summary>
    public bool SocketKeepAlive
    {
        get; init;
    }


    /// <summary>Gets or initializes whether any FTPS server certificate is accepted.</summary>
    /// <remarks>Enabling this option disables normal server certificate validation and should only be used deliberately.</remarks>
    public bool AcceptAnyCertificate
    {
        get; init;
    }


    /// <summary>Gets or initializes whether the FTPS server certificate revocation list is checked.</summary>
    public bool ValidateCertificateRevocation
    {
        get; init;
    }


    /// <summary>Gets or initializes the optional encoding name used for FTP commands and file names.</summary>
    public string? EncodingName
    {
        get; init;
    }
}
