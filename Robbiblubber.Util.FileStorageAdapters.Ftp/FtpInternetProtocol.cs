namespace Robbiblubber.Util.FileStorageAdapters.Ftp;



/// <summary>Specifies the IP protocol versions allowed for an FTP connection.</summary>
public enum FtpInternetProtocol
{
    /// <summary>Allows both IPv4 and IPv6.</summary>
    ANY,
    /// <summary>Allows IPv4 only.</summary>
    IPV4,
    /// <summary>Allows IPv6 only.</summary>
    IPV6
}
