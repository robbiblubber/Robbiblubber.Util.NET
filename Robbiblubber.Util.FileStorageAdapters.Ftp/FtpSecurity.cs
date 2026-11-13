namespace Robbiblubber.Util.FileStorageAdapters.Ftp;



/// <summary>Specifies how an FTP connection is secured.</summary>
public enum FtpSecurity
{
    /// <summary>Uses unencrypted FTP.</summary>
    NONE,
    /// <summary>Connects using FTP and upgrades the connection to TLS.</summary>
    EXPLICIT_TLS,
    /// <summary>Establishes an encrypted FTPS connection immediately.</summary>
    IMPLICIT_TLS
}
