# robbiblubber.org Local Ollama Library

The robbiblubber.org Local Ollama Library connects .NET applications to a
local Ollama server. Applications running under the same user account can
share one installation and its installed models. On Windows, the library
can also locate, start, and install Ollama. On Linux and macOS, it can
connect to a server that is already running.

The library targets .NET 8 and .NET 10 and can be used by adding a project
reference to `Robbiblubber.Util.LocalOllama`. It has no external dependencies
on UI frameworks or NuGet packages.

The repository can be found at https://github.com/robbiblubber/Robbiblubber.Util.NET.
For general information see http://robbiblubber.org/.

The robbiblubber.org Local Ollama Library is provided under the MIT license
and may be used without restrictions under the conditions of this license
agreement.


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
