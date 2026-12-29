# Language Models Library

Language model configuration, client creation and model testing for Ollama,
OpenAI-compatible APIs and GitHub Copilot, for .NET 10. No platform-dependent
code.

![License: MIT](https://img.shields.io/badge/license-MIT-blue)

[Website](https://robbiblubber.org/en/projects/util/) ·
[Repository](https://github.com/robbiblubber/Robbiblubber.Util.NET) ·
[Issues](https://github.com/robbiblubber/Robbiblubber.Util.NET/issues)


## Quick start

Add a project reference:

```
dotnet add reference ..\Robbiblubber.Util.LanguageModels\Robbiblubber.Util.LanguageModels.csproj
```

```csharp
using Microsoft.Extensions.AI;
using Robbiblubber.Util.LanguageModels;

ModelConfigurationStatus status = ModelConfigurationFile.GetStatus("settings.dat", shared: true, enabled: true);

if(status.Enabled && status.IsConfigured)
{
	using IChatClient chat = status.CreateChatClient();
	ChatResponse response = await chat.GetResponseAsync("Say hello.");

	Console.WriteLine(response.Text);
}
```

**Contents:** [Connecting an application](#connecting-an-application) · [Chat](#chat) · [GitHub Copilot](#github-copilot) · [Loading and saving](#loading-and-saving) · [Related libraries](#related-libraries)


## Overview

The robbiblubber.org Language Models Library provides model configuration,
client creation and model testing. It supports Ollama, OpenAI-compatible APIs
and GitHub Copilot. The dialogs are provided by [Language Models
Controls](../Robbiblubber.Util.LanguageModels.Controls/readme.md) for Windows
Forms and [Language Models Controls for
Eto.Forms](../Robbiblubber.Util.LanguageModels.Controls.Eto/readme.md).

## Connecting an application

The application owns the AI enable switch and selects its settings file or
the shared one. **`ModelConfigurationFile.GetStatus`** reports `Enabled`,
`IsConfigured`, any configuration `Issue` and the effective `ApiType`,
`BaseUrl` and `Model`. These checks use the saved settings. To make
an OpenAI-compatible request, check both `Enabled` and `IsConfigured`
then call **`CreateHttpClient()`** on the status to obtain a caller-owned
client with the selected address and authentication.

For a loaded configuration or draft, use **`ModelConfiguration.GetStatus`**
to check its settings and **`TestAsync`** to send a fixed test message.
**`ModelConfiguration.Provider`**, **`ApiType`** and **`Model`** describe the
active profile. Ollama uses the OpenAI-compatible inference API, with the
`/v1/` path derived from the configured Ollama server root. For another
OpenAI-compatible provider, configure its API base address, model ID and
any required API key. For Azure OpenAI, use the resource's `/openai/v1/`
base address and a Chat Completions deployment name as the model.

Use **`PrepareAsync`** to prepare the model before accepting changed settings.
With an HTTP loopback Ollama server root, preparation uses the running instance
or starts or installs Ollama as needed. Ollama pulls a missing model into its
own model directory. The dialog lists the installed models, the local models
that Ollama recommends and a built-in selection of downloadable models; any
other name can be entered. For an Ollama server on another host, the model dropdown
lists its installed models and its administrator installs additional models.
For an OpenAI-compatible provider, the dropdown requests its catalog. A known
model ID can also be entered directly in the dialog.

## Chat

**`CreateChatClient()`** on the status or on a loaded configuration returns a
caller-owned `IChatClient` from `Microsoft.Extensions.AI` for all three
providers. Use `GetStreamingResponseAsync` to show an answer while it is
generated, or `GetResponseAsync` for the complete answer. Pass the whole
conversation with each request and put system instructions in
`ChatOptions.Instructions`. Without instructions, GitHub Copilot adds its own
system prompt for programming to every new conversation (about 2700 tokens).

`ChatOptions.Reasoning.Effort` limits how much the model thinks before it
answers. A model that does not support the effort gets the nearest one, or none.

Tools in `ChatOptions.Tools` that are `AIFunction` instances, for example
from `AIFunctionFactory.Create`, are invoked automatically while the answer
is generated. The updates report each call as a `FunctionCallContent` with
`InformationalOnly` set, followed by a `FunctionResultContent`. A tool that
must ask the user before it runs does so inside its function. With Ollama
or an OpenAI-compatible API, a tool that is only a declaration ends the
response with `ChatFinishReason.ToolCalls` and leaves the call to the
application. The model needs to support tool calling.

With GitHub Copilot, a Copilot session keeps the conversation. Continuing
the same conversation sends only the new user message; any other history
starts a new session that receives the earlier messages as a transcript.
All tools must be `AIFunction` instances, and the runtime's built-in tools
remain unavailable. Dispose the client to stop the Copilot runtime.

## GitHub Copilot

The Copilot profile uses **`ModelApiType.GITHUB_COPILOT`** and has no HTTP base
address. The settings file contains the provider and model ID. The Copilot
runtime stores the current user's sign-ins in its credential store. Several
accounts can be signed in; **`CopilotAccount`** selects one by its GitHub user
name. If it is empty, the default account of the runtime is used.
Use **`CompleteWithCopilotAsync`** on the loaded configuration to send a text
prompt, or **`TestAsync`** for the fixed test message.
Update applications that use the same shared settings before selecting Copilot
in that file. A file with Copilot selected uses DDN format version 2.

The Copilot SDK (`Microsoft.Copilot.SDK`) acquires its matching runtime during the build. Include
the generated `runtimes` directory in application distributions. For Windows
publishes built on a different operating system, select a Windows runtime
identifier such as `win-x64` or `win-arm64`.

## Loading and saving

Create **`ModelConfigurationFile`** with the application's path and the chosen
scope. The shared scope uses
`%LOCALAPPDATA%\robbiblubber.org\LanguageModels\settings.dat`.
**`IsPasswordProtected`** reports the state of the selected file without opening
a password dialog. **`Read`** returns that file's configuration or defaults if
the file does not exist. **`Save`** writes just the selected file.

Password protection uses Spellbook Argon2 and AES-GCM for the entire file.
On Windows, if no file password is set, the API key is protected separately
with Windows DPAPI for the current user. After moving a file to another Windows
account, enter the API key again. Outside Windows, a file password is required
to save a configuration containing an API key. Password-protected files from
previous versions remain readable.

Command-line tools use **`ModelConfiguration.GetToolFile(tool)`** as their
application file (`...\LanguageModels\tools\<tool>.dat`) and load it with
`ModelConfiguration.Load(ModelConfiguration.GetToolFile("docw"))`, which falls
back to the shared settings while the tool has no own file. The
[`llmcfg`](../Robbiblubber.Util.LanguageModels.Cli/readme.md) command edits
the shared settings, a tool's settings (`--tool`) or any file (`--file`).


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
| [`Robbiblubber.Util.LanguageModels`](https://github.com/robbiblubber/Robbiblubber.Util.NET/tree/master/Robbiblubber.Util.LanguageModels) | Language model configuration, chat clients and model testing (this library) |
| [`Robbiblubber.Util.LanguageModels.Cli`](https://github.com/robbiblubber/Robbiblubber.Util.NET/tree/master/Robbiblubber.Util.LanguageModels.Cli) | Command-line tool (`llmcfg`) for the model settings |
| [`Robbiblubber.Util.LanguageModels.Controls`](https://github.com/robbiblubber/Robbiblubber.Util.NET/tree/master/Robbiblubber.Util.LanguageModels.Controls) | Language model dialogs for Windows Forms |
| [`Robbiblubber.Util.LanguageModels.Controls.Eto`](https://github.com/robbiblubber/Robbiblubber.Util.NET/tree/master/Robbiblubber.Util.LanguageModels.Controls.Eto) | Language model dialogs for Eto.Forms |
| [`Robbiblubber.Util.LocalOllama`](https://github.com/robbiblubber/Robbiblubber.Util.NET/tree/master/Robbiblubber.Util.LocalOllama) | Connection to a local Ollama server |


## License

MIT

