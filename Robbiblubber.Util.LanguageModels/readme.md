# robbiblubber.org Language Models Library

The robbiblubber.org Language Models Library provides shared language model
configuration, connection settings and model testing for applications. It
targets .NET 8 and .NET 10. The Windows Forms dialogs are provided by the
[Language Models Controls Library](../Robbiblubber.Util.LanguageModels.Controls/readme.md).

The library is part of [Robbiblubber.Util.NET](https://github.com/robbiblubber/Robbiblubber.Util.NET).
For general information see [robbiblubber.org](https://robbiblubber.org/).
Add a project reference to `Robbiblubber.Util.LanguageModels` to use the library.


## Usage

The application stores its own AI enable switch and chooses either its own
settings file or the shared file. Pass those choices to `GetStatus` when an
AI feature needs the configuration.

```csharp
using Robbiblubber.Util.LanguageModels;

static HttpClient? OpenModelClient(string applicationFile, bool shared,
                                   bool enabled, string? password = null)
{
    ModelConfigurationStatus status =
        ModelConfigurationFile.GetStatus(applicationFile, shared, enabled, password);

    if(!status.Enabled || !status.IsConfigured) { return null; }

    return status.ApiType == ModelApiType.OPENAI_COMPATIBLE
        ? status.CreateHttpClient()
        : null;
}
```

- `Enabled` reflects the application's setting. `IsConfigured` reports
  whether the required values are present. `Issue` explains incomplete
  configurations, such as a locked file or a missing model.
- `ApiType` selects the protocol. `BaseUrl` is the effective HTTP address
  when applicable, and `Model` is the model ID or deployment name.
- `GetStatus` checks the settings without contacting the provider. Use
  `TestAsync` on a loaded `ModelConfiguration` to send a short test prompt.
  The result indicates whether the provider returned text.
- The example opens a caller-owned HTTP client. A feature that also supports
  GitHub Copilot can use the Copilot SDK for that API type.


## Providers

| Provider | API type | Configuration |
| --- | --- | --- |
| Ollama | `OPENAI_COMPATIBLE` | Ollama server root and model name. The library adds `v1/` to the HTTP base address used for inference. |
| OpenAI-compatible API | `OPENAI_COMPATIBLE` | API base address, model ID and optional key. Use the versioned base path, such as `https://api.openai.com/v1/`. For a supported Azure OpenAI endpoint, use the resource's `/openai/v1/` base path and the deployment name as the model ID. |
| GitHub Copilot | `GITHUB_COPILOT` | Copilot model ID. The runtime uses the current user's sign-in. `BaseUrl` is null. |

`ModelConfiguration.Provider` identifies the active profile. Each profile
keeps its own fields, so switching providers preserves the other selections.
`ModelConfiguration.ApiType` and `ModelConfiguration.Model` describe the
active selection. An application feature decides which API types it supports.

Call `PrepareAsync(status, lookUp, token)` before committing a changed
configuration when the selected Ollama endpoint or model may need setup.
With a loopback HTTP server root, preparation can start or install Ollama
through the [Local Ollama Library](../Robbiblubber.Util.LocalOllama/readme.md)
and download the selected model if it is missing. For another Ollama
endpoint, preparation checks that the selected model is already installed
on the server. For OpenAI-compatible providers and GitHub Copilot, use
`TestAsync` for a connection and model check.


## Configuration files

`ModelConfigurationFile(applicationFile, shared)` opens the selected DDN
file. The application supplies its own file path. On Windows, the shared file
is `%LOCALAPPDATA%\robbiblubber.org\LanguageModels\settings.dat`.

- `Exists` reports whether the selected file exists. `IsPasswordProtected`
  can be checked before asking for a password.
- `Read(password)` returns a `ModelConfiguration` from the selected file.
  A missing file returns the initial Ollama configuration.
- `Save(configuration, password)` writes to the selected scope and checks
  whether another application changed the file since it was opened. If it has
  changed, reopen the file before saving again.

A file password protects the entire configuration with Spellbook Argon2 and
AES-GCM. With no file password on Windows, the API key is stored using
Windows DPAPI for the current user. After copying such a file to another
Windows account, enter the key again. Outside Windows, use a file password
when saving a configuration that contains an API key.


## GitHub Copilot deployment

The GitHub Copilot SDK acquires its matching runtime during the build.
Include the generated `runtimes` directory and the Copilot CLI license in
application distributions. When publishing for Windows from another
operating system, specify the Windows runtime identifier, such as
`win-x64` or `win-arm64`.

The DDN file stores the provider and model ID. The Copilot runtime manages
the sign-in separately. A file with Copilot selected uses DDN format version
2. Update applications that share the same file before selecting Copilot
in it.
