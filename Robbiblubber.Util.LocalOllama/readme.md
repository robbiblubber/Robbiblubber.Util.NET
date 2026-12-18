# Local Ollama Library

Connects .NET 10 applications to a local Ollama server, shared between
applications of the same user. Can locate, start and install Ollama on Windows.

[![License: MIT](https://img.shields.io/badge/license-MIT-blue)](https://github.com/robbiblubber/Robbiblubber.Util.NET/blob/master/Robbiblubber.Util.LocalOllama/license.txt)

[Website](https://robbiblubber.org/en/projects/util/) ·
[Repository](https://github.com/robbiblubber/Robbiblubber.Util.NET) ·
[Issues](https://github.com/robbiblubber/Robbiblubber.Util.NET/issues)


## Quick start

Add a project reference:

```
dotnet add reference ..\Robbiblubber.Util.LocalOllama\Robbiblubber.Util.LocalOllama.csproj
```

```csharp
using Robbiblubber.Util.LocalOllama;

OllamaSetup setup = new();
OllamaConnection connection = await setup.EnsureConnectedAsync();

using HttpClient client = connection.CreateHttpClient(openAiCompatible: true);
```

**Contents:** [Connecting to Ollama](#connecting-to-ollama) · [Windows Setup](#windows-setup) · [Example](#example) · [Progress and Cancellation](#progress-and-cancellation) · [Related libraries](#related-libraries)


## Overview

The robbiblubber.org Local Ollama Library connects .NET applications to a
local Ollama server. Applications running under the same user account can
share one installation and its installed models. On Windows, the library
can also locate, start, and install Ollama. On Linux and macOS, it can
connect to a server that is already running.

The library has no external dependencies on UI frameworks or NuGet packages.

## Connecting to Ollama

**`OllamaSetup`** uses `http://127.0.0.1:11434/` by default. To use a
different local port, pass a loopback HTTP origin such as
`http://localhost:11435/` to the constructor. Supply the root path with no
credentials, query or fragment. The connection supplies the appropriate
base address for native requests or the OpenAI-compatible API. To configure
a remote Ollama server in an application, use the Language Models library.

- Use `TryConnectAsync()` to check whether Ollama is available. It returns
  an `OllamaConnection` on success or `null` if the connection is refused.
  A timeout, HTTP error, or invalid model list raises an exception.
- Use `EnsureConnectedAsync()` when the application needs a connection. It
  reuses a running server and can start an existing Windows installation.
- Use `EnsureConnectedAsync(installIfMissing: true)` for a Windows setup
  action that may also download and install Ollama.

**`OllamaConnection`** exposes the server root through `BaseAddress` and the
OpenAI-compatible API address through `OpenAiBaseAddress`. Its `Models`
property lists the model names returned by `GET /api/tags` at connection
time. An empty list is valid, for example immediately after installation.


## Windows Setup

`OllamaSetup.FindInstallation()` looks for `ollama.exe` in the installer
registry entries, the default per-user installation directory, and the
directories on `PATH`. It returns the executable path if found.

If installation is requested and the executable is missing, the library
downloads the official Windows installer, verifies its Authenticode signature
and publisher, and runs it silently. If the API still needs to be started,
the library runs `ollama serve` and waits for the API to respond.

A per-user lock coordinates setup when two applications request Ollama at
the same time. The server remains available to other applications when the
application that started it closes. Update an existing installation through
Ollama's own update process.


## Example

```csharp
using Robbiblubber.Util.LocalOllama;

// Call from a setup action that allows Ollama to be installed.
static async Task<HttpClient> OpenLocalAiClientAsync(CancellationToken cancellationToken)
{
    OllamaSetup setup = new();
    OllamaConnection connection = await setup.EnsureConnectedAsync(
        installIfMissing: true, cancellationToken: cancellationToken);

    return connection.CreateHttpClient(openAiCompatible: true);
}
```

The returned client uses the OpenAI-compatible base address ending in
`/v1/`. For example, a request to `"models"` resolves to `/v1/models`.
Use `CreateHttpClient()` for native paths such as `"api/tags"`. The caller
owns the client and can reuse it for the application session.

For applications that let the user choose a provider and model, see
[Language Models](../Robbiblubber.Util.LanguageModels/readme.md). Its
preparation step uses this library to connect to local Ollama and can then
download the selected model into Ollama's model directory.


## Progress and Cancellation

Pass an `IProgress<OllamaSetupProgress>` to `EnsureConnectedAsync()` to
display the current setup stage. During the installer download,
`BytesReceived` gives the number of bytes transferred and `TotalBytes`
gives the download size when available.

Both connection methods accept a `CancellationToken`. Cancellation can
interrupt a download or a wait for the server. Once the Windows installer
has started, the library waits for it to exit before reporting cancellation.


## Related libraries

| Library | Purpose |
|---------|---------|
| [`Robbiblubber.Util.ConsoleToolkit`](https://www.nuget.org/packages/Robbiblubber.Util.ConsoleToolkit) | Progress bar and spinner for console applications |
| [`Robbiblubber.Util.FileStorageAdapters`](https://www.nuget.org/packages/Robbiblubber.Util.FileStorageAdapters) | Common API for file-oriented storage systems |
| [`Robbiblubber.Util.FileStorageAdapters.LocalFileSystem`](https://www.nuget.org/packages/Robbiblubber.Util.FileStorageAdapters.LocalFileSystem) | Local file system adapter |
| [`Robbiblubber.Util.FileStorageAdapters.Ftp`](https://www.nuget.org/packages/Robbiblubber.Util.FileStorageAdapters.Ftp) | FTP and FTPS adapter |
| [`Robbiblubber.Util.FileStorageAdapters.Ssh`](https://www.nuget.org/packages/Robbiblubber.Util.FileStorageAdapters.Ssh) | SSH and SFTP adapters |
| [`Robbiblubber.Util.FileStorageAdapters.SharePoint`](https://www.nuget.org/packages/Robbiblubber.Util.FileStorageAdapters.SharePoint) | SharePoint Online adapter |
| [`Robbiblubber.Util.FileStorageAdapters.Shell`](https://github.com/robbiblubber/Robbiblubber.Util.NET/tree/master/Robbiblubber.Util.FileStorageAdapters.Shell) | Universal shell (`rush`) for file storage adapters |
| [`Robbiblubber.Util.PdfText`](https://www.nuget.org/packages/Robbiblubber.Util.PdfText) | PDF text extraction with OCR support |
| [`Robbiblubber.Util.PdfText.Cli`](https://github.com/robbiblubber/Robbiblubber.Util.NET/tree/master/Robbiblubber.Util.PdfText.Cli) | Command-line tool (`xpdf`) for PDF text extraction |
| [`Robbiblubber.Util.LanguageModels`](https://github.com/robbiblubber/Robbiblubber.Util.NET/tree/master/Robbiblubber.Util.LanguageModels) | Language model configuration, chat clients and model testing |
| [`Robbiblubber.Util.LanguageModels.Controls`](https://github.com/robbiblubber/Robbiblubber.Util.NET/tree/master/Robbiblubber.Util.LanguageModels.Controls) | Language model dialogs for Windows Forms |
| [`Robbiblubber.Util.LanguageModels.Controls.Eto`](https://github.com/robbiblubber/Robbiblubber.Util.NET/tree/master/Robbiblubber.Util.LanguageModels.Controls.Eto) | Language model dialogs for Eto.Forms |
| [`Robbiblubber.Util.LocalOllama`](https://github.com/robbiblubber/Robbiblubber.Util.NET/tree/master/Robbiblubber.Util.LocalOllama) | Connection to a local Ollama server (this library) |


## License

[MIT](https://github.com/robbiblubber/Robbiblubber.Util.NET/blob/master/Robbiblubber.Util.LocalOllama/license.txt)

