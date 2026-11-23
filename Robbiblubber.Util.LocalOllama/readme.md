# robbiblubber.org Local Ollama Library

The robbiblubber.org Local Ollama Library connects .NET applications to a
local Ollama server. Applications running under the same user account can
share one installation, server and set of installed models. On Windows,
the library can also locate, start and install Ollama. On Linux and macOS,
it connects to an already running server.

The library targets .NET 8 and .NET 10 and has no external dependencies on
UI frameworks or NuGet packages. Add a project reference to
`Robbiblubber.Util.LocalOllama` to use the library.

The library is part of [Robbiblubber.Util.NET](https://github.com/robbiblubber/Robbiblubber.Util.NET).
For general information see [robbiblubber.org](https://robbiblubber.org/).

The robbiblubber.org Local Ollama Library is provided under the MIT license
and may be used under the conditions of this [license agreement](license.txt).


## Usage

Use `EnsureConnectedAsync` when the application needs a connection. The
following example allows automatic installation and returns a client for
the OpenAI-compatible API.

```csharp
using Robbiblubber.Util.LocalOllama;

static async Task<HttpClient> OpenLocalAiClientAsync(
    bool installIfMissing, CancellationToken cancellationToken,
    IProgress<OllamaSetupProgress>? progress = null)
{
    OllamaSetup setup = new();
    OllamaConnection connection = await setup.EnsureConnectedAsync(
        installIfMissing: installIfMissing, progress: progress,
        cancellationToken: cancellationToken);

    return connection.CreateHttpClient(openAiCompatible: true);
}
```

- `OllamaSetup` defaults to `http://127.0.0.1:11434/`. For another local
  port, pass the loopback HTTP server root to the constructor, for example
  `new OllamaSetup(new Uri("http://127.0.0.1:11435/"))`.
- `TryConnectAsync` checks the API without starting or installing Ollama.
  It returns null when the connection is refused. A timeout, an HTTP
  error or an invalid model list raises an exception.
- `EnsureConnectedAsync` reuses a running server or starts an existing
  Windows installation. Pass `installIfMissing: true` to allow a download
  and installation when Ollama cannot be found.


## Connection and models

| Member | Result |
| --- | --- |
| `BaseAddress` | Server root for native requests such as `api/tags`. |
| `OpenAiBaseAddress` | Base address ending in `/v1/` for requests such as `models`. |
| `Models` | Model names reported by `GET /api/tags` when the connection was checked. An empty list is valid. |
| `CreateHttpClient(openAiCompatible)` | A caller-owned HTTP client. The default uses the native server root. Pass `true` for the OpenAI-compatible base address. |

Call `TryConnectAsync` again to refresh the model list after adding models.
Applications can manage models and send inference requests through the
returned HTTP client. The
[Language Models Library](../Robbiblubber.Util.LanguageModels/readme.md)
uses this library to prepare a selected local model in its configuration flow.


## Windows setup

`OllamaSetup.FindInstallation()` searches installer registry entries, the
default per-user installation directory and the directories listed on
`PATH`. It returns the executable path if found.

When installation is allowed and the executable is missing, the library
downloads the official Windows installer, verifies its Authenticode
signature and publisher, and runs it silently. If needed, it then runs
`ollama serve` and waits for the API. A per-user lock coordinates setup
when multiple applications request it at the same time. The server stays
available when the application that started it closes.

For updates, use Ollama's own update mechanism or installer. The library
reuses an existing executable on subsequent connections.


## Progress and cancellation

Pass an `IProgress<OllamaSetupProgress>` to `EnsureConnectedAsync` to
display the current setup stage. The stages cover installer download,
verification, installation, server startup and waiting for the API.
`BytesReceived` reports the number of bytes transferred. `TotalBytes` is
available when the server reports the installer size.

Both connection methods accept a `CancellationToken`. Cancellation can
interrupt a download or a wait for the API. Once the Windows installer has
started, the library waits for it to finish before reporting cancellation.
