# FTP File Storage Adapter Library

File storage adapter for FTP and FTPS servers for .NET 10.

[![NuGet](https://img.shields.io/nuget/v/Robbiblubber.Util.FileStorageAdapters.Ftp)](https://www.nuget.org/packages/Robbiblubber.Util.FileStorageAdapters.Ftp)
[![Downloads](https://img.shields.io/nuget/dt/Robbiblubber.Util.FileStorageAdapters.Ftp)](https://www.nuget.org/packages/Robbiblubber.Util.FileStorageAdapters.Ftp)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue)](https://github.com/robbiblubber/Robbiblubber.Util.NET/blob/master/Robbiblubber.Util.FileStorageAdapters.Ftp/license.txt)

[Website](https://robbiblubber.org/en/projects/util/) ·
[Repository](https://github.com/robbiblubber/Robbiblubber.Util.NET) ·
[Issues](https://github.com/robbiblubber/Robbiblubber.Util.NET/issues)


## Quick start

```
dotnet add package Robbiblubber.Util.FileStorageAdapters.Ftp
```

```csharp
using Robbiblubber.Util.FileStorageAdapters;
using Robbiblubber.Util.FileStorageAdapters.Ftp;

using FtpAdapter adapter = new("ftp.example.org", 21, "username", "password");
IDirectory directory = adapter.OpenDirectory("/incoming");

IFile source = await directory.GetFileAsync("report.txt");
await using Stream content = await source.ReadAsync();
```

**Contents:** [Opening a Directory](#opening-a-directory) · [Connection Settings](#connection-settings) · [Persisted Attachment Configurations](#persisted-attachment-configurations) · [Supported Operations](#supported-operations) · [Paths and Metadata](#paths-and-metadata) · [Example](#example) · [Concurrent access and buffered reads](#concurrent-access-and-buffered-reads) · [Conflict guarantees](#conflict-guarantees) · [Related packages](#related-packages)


## Overview

The robbiblubber.org FTP File Storage Adapter Library provides access to FTP
and FTPS servers through the common API defined by the FileStorageAdapters
Library. Files and directories are exposed through `IFile`, `IDirectory`, and
`IElement`.

## Opening a Directory

Connection behavior can be configured with `FtpAdapterOptions`:

```csharp
using Robbiblubber.Util.FileStorageAdapters;
using Robbiblubber.Util.FileStorageAdapters.Ftp;

FtpAdapterOptions options = new()
{
    Security = FtpSecurity.EXPLICIT_TLS,
    DataConnectionMode = FtpDataConnectionMode.PASSIVE,
    InternetProtocol = FtpInternetProtocol.ANY,
    ConnectTimeout = TimeSpan.FromSeconds(30),
    DataConnectionConnectTimeout = TimeSpan.FromSeconds(30),
    SocketKeepAlive = true
};

using FtpAdapter adapter = new("ftp.example.org", 21, "username", "password", options);
IDirectory directory = adapter.OpenDirectory("/incoming");
```

The directory must already exist. Keep the adapter alive while using its
elements, and dispose it after those operations are complete. Completed read snapshots remain usable after adapter disposal.


## Connection Settings

`FtpSecurity.NONE`, `EXPLICIT_TLS`, and `IMPLICIT_TLS` select plain FTP, explicit
FTPS, and implicit FTPS. The default is `NONE`; select a TLS mode explicitly
when encryption is required. FTPS and SFTP are different protocols; use
`SftpAdapter` from the SSH adapter library for an SFTP server.

Options also cover active or passive data connections, IP protocol selection,
control and data connection timeouts, keep-alive, and command/name encoding.

Normal FTPS server certificate validation is enabled by default. Set `AcceptAnyCertificate` only
for deliberately insecure connections, for example in a controlled test environment.

## Persisted Attachment Configurations

`FtpAttachConfig` exposes the FTP connection parameters as properties. It can be created from a host or
from an existing `FtpAdapter`. Serialized configurations are opened provider-neutrally through
`AttachConfig.Open`:

```csharp
using System.Text.Json.Nodes;

FtpAttachConfig config = new(adapter)
{
    InitialPath = "/incoming"
};

JsonObject data = config.Serialize();
AttachConfig restored = AttachConfig.Open(data);
using FtpAdapter restoredAdapter = (FtpAdapter) restored.CreateAdapter();
IDirectory restoredDirectory = restoredAdapter.OpenDirectory(restored.InitialPath);
```

The JSON representation contains a format version and the `ftp` adapter discriminator. If a password
is configured, it is part of the serialized configuration. The shell can protect the complete serialized
configuration with its `attach --save --password` option.


## Supported Operations

The adapter supports listing, path lookup, name filtering, stream-based reads,
file and directory creation and deletion, recursive copy and move, and local
upload and download through the common FileStorageAdapters API.

Files can be transferred to and from other adapters through streams. Directory
transfers are recursive. `CopyToAsync(destination)` places the source inside
the destination directory under its existing name; the overload with a `name`
argument selects a different destination name.

Existing content is not overwritten unless `overwrite` is `true`. Copying a
directory into an existing directory of the same name with overwrite enabled
merges the contents and retains unrelated destination files. Cross-adapter
moves copy the content before deleting the source and are not atomic.


## Paths and Metadata

`/` denotes the root exposed by the FTP server. The initial directory is a
starting point, not an additional navigation boundary. Relative paths are
resolved from the directory context; `.` and `..` are supported, and both `/`
and `\` are accepted as logical separators.

Metadata depends on the server's listing and command support. Directory sizes
are calculated recursively and can require many server requests. Content types
and ETags are returned as `null`.


## Example

With `directory` opened as shown above:

```csharp
IFile source = await directory.GetFileAsync("report.txt");
await using Stream content = await source.ReadAsync();

IDirectory output = await directory.CreateDirectoryAsync("processed");
IFile copy = await output.CreateFileAsync("report.txt", content, overwrite: true);
Console.WriteLine(copy.Path);
```

Streams returned by `ReadAsync` are owned by the caller and must be disposed.
Streams supplied to `CreateFileAsync` remain owned by the caller and are not
disposed by the adapter.


## Concurrent access and buffered reads

Client operations on one adapter are serialized. `ReadAsync` downloads the entire
file into temporary local storage before returning a read-only, seekable stream.
The returned stream does not hold the adapter connection or its operation gate.
Dispose each returned stream to remove its temporary storage. Each stream supports
one consumer; do not concurrently read, seek or dispose that same stream.

`DisposeAsync` rejects new client accesses and waits for the active client access
before closing the connection. `Dispose` waits synchronously for the same result.
A copy or recursive transfer consists of several accesses and can fail between
steps if its adapter is closed early. Neither copies nor moves are transactions.

Use an exclusively owned client; externally supplied streams must not re-enter
the destination adapter from their read or dispose callbacks during an upload.
See `THREAD-SAFETY-PLAN.md` in the source archive for the implementation stage,
remaining conflict-handling work and validation status.


## Conflict guarantees

Standard FTP cannot atomically create a caller-named file only if absent. The existence check is serialized within one adapter, but other clients can still race it. Do not rely on overwrite:false as a cross-client create-only guarantee.


## Related packages

| Library | Purpose |
|---------|---------|
| [`Robbiblubber.Util.ConsoleToolkit`](https://www.nuget.org/packages/Robbiblubber.Util.ConsoleToolkit) | Progress bar and spinner for console applications |
| [`Robbiblubber.Util.FileStorageAdapters`](https://www.nuget.org/packages/Robbiblubber.Util.FileStorageAdapters) | Common API for file-oriented storage systems |
| [`Robbiblubber.Util.FileStorageAdapters.LocalFileSystem`](https://www.nuget.org/packages/Robbiblubber.Util.FileStorageAdapters.LocalFileSystem) | Local file system adapter |
| [`Robbiblubber.Util.FileStorageAdapters.Ftp`](https://www.nuget.org/packages/Robbiblubber.Util.FileStorageAdapters.Ftp) | FTP and FTPS adapter (this library) |
| [`Robbiblubber.Util.FileStorageAdapters.Ssh`](https://www.nuget.org/packages/Robbiblubber.Util.FileStorageAdapters.Ssh) | SSH and SFTP adapters |
| [`Robbiblubber.Util.FileStorageAdapters.SharePoint`](https://www.nuget.org/packages/Robbiblubber.Util.FileStorageAdapters.SharePoint) | SharePoint Online adapter |
| [`Robbiblubber.Util.FileStorageAdapters.Shell`](https://github.com/robbiblubber/Robbiblubber.Util.NET/tree/master/Robbiblubber.Util.FileStorageAdapters.Shell) | Universal shell (`rush`) for file storage adapters |
| [`Robbiblubber.Util.PdfText`](https://www.nuget.org/packages/Robbiblubber.Util.PdfText) | PDF text extraction with OCR support |
| [`Robbiblubber.Util.PdfText.Cli`](https://github.com/robbiblubber/Robbiblubber.Util.NET/tree/master/Robbiblubber.Util.PdfText.Cli) | Command-line tool (`xpdf`) for PDF text extraction |
| [`Robbiblubber.Util.LanguageModels`](https://github.com/robbiblubber/Robbiblubber.Util.NET/tree/master/Robbiblubber.Util.LanguageModels) | Language model configuration, chat clients and model testing |
| [`Robbiblubber.Util.LanguageModels.Controls`](https://github.com/robbiblubber/Robbiblubber.Util.NET/tree/master/Robbiblubber.Util.LanguageModels.Controls) | Language model dialogs for Windows Forms |
| [`Robbiblubber.Util.LanguageModels.Controls.Eto`](https://github.com/robbiblubber/Robbiblubber.Util.NET/tree/master/Robbiblubber.Util.LanguageModels.Controls.Eto) | Language model dialogs for Eto.Forms |
| [`Robbiblubber.Util.LocalOllama`](https://github.com/robbiblubber/Robbiblubber.Util.NET/tree/master/Robbiblubber.Util.LocalOllama) | Connection to a local Ollama server |


## License

[MIT](https://github.com/robbiblubber/Robbiblubber.Util.NET/blob/master/Robbiblubber.Util.FileStorageAdapters.Ftp/license.txt)

