namespace Robbiblubber.Util.FileStorageAdapters.Ftp;



/// <summary>Specifies how FTP data connections are established.</summary>
public enum FtpDataConnectionMode
{
    /// <summary>Uses EPSV and falls back to PASV when necessary.</summary>
    PASSIVE,
    /// <summary>Uses EPRT and falls back to PORT when necessary.</summary>
    ACTIVE
}
