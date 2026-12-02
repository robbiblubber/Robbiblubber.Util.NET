# robbiblubber.org Language Models Library

The robbiblubber.org Language Models Library provides model configuration,
client creation and model testing for .NET 8 and .NET 10. It supports
Ollama, OpenAI-compatible APIs and GitHub Copilot. The Windows Forms dialogs
are provided by [Language Models Controls](../Robbiblubber.Util.LanguageModels.Controls/readme.md).

The repository can be found at [Robbiblubber.Util.NET](https://github.com/robbiblubber/Robbiblubber.Util.NET).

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
own model directory. For an Ollama server on another host, the model dropdown
lists its installed models and its administrator installs additional models.
For an OpenAI-compatible provider, the dropdown requests its catalog. A known
model ID can also be entered directly in the dialog.

## Chat

**`CreateChatClient()`** on the status or on a loaded configuration returns a
caller-owned `IChatClient` from `Microsoft.Extensions.AI` for all three
providers. Use `GetStreamingResponseAsync` to show an answer while it is
generated, or `GetResponseAsync` for the complete answer. Pass the whole
conversation with each request and put system instructions in
`ChatOptions.Instructions`.

Tools in `ChatOptions.Tools` that are `AIFunction` instances, for example
from `AIFunctionFactory.Create`, are invoked automatically while the answer
is generated. The updates report each call as a `FunctionCallContent` with
`InformationalOnly` set, followed by a `FunctionResultContent`. A tool that
must ask the user before it runs does so inside its function. With Ollama
or an OpenAI-compatible API, a tool that is only a declaration ends the
response with `ChatFinishReason.ToolCalls` and leaves the call to the
application. The model needs to support tool calling.

For a single request using the model selected in settings:

```csharp
using Microsoft.Extensions.AI;
using Robbiblubber.Util.LanguageModels;

static async Task<string> TranslateAsync(ModelConfiguration model, string paragraph,
                                         CancellationToken cancellationToken)
{
    using IChatClient client = model.CreateChatClient();
    ChatOptions options = new() { Instructions = "Translate the paragraph into idiomatic German." };
    ChatMessage[] messages = [new ChatMessage(ChatRole.User, paragraph)];
    ChatResponse response = await client.GetResponseAsync(messages, options, cancellationToken);
    return response.Text;
}
```

For a batch of independent paragraphs, reuse the client and pass a fresh
message list for each request. For interactive chat, keep the history.

With GitHub Copilot, end the message list with a user message. A Copilot
session keeps the conversation. Continuing
the same conversation sends only the new user message; any other history
starts a new session that receives the earlier messages as a transcript.
A model override in `ChatOptions.ModelId` takes effect when the adapter creates
a session. To switch models during a continuing conversation, create a new
client for the selected model and pass the conversation history. The HTTP
adapter reads `ModelId` on each request.

All tools must be `AIFunction` instances, and the runtime's built-in tools
remain unavailable. Dispose the client to stop the Copilot runtime.

## GitHub Copilot

The Copilot profile uses **`ModelApiType.GITHUB_COPILOT`** and has no HTTP base
address. The settings file contains the provider and model ID. The Copilot
runtime stores the current user's sign-in in its credential store.
Use **`CompleteWithCopilotAsync`** on the loaded configuration to send a text
prompt, or **`TestAsync`** for the fixed test message.
Update applications that use the same shared settings before selecting Copilot
in that file. A file with Copilot selected uses DDN format version 2.

The GitHub Copilot SDK acquires its matching runtime during the build. Include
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
