# Language Models Controls Library

Model selection, test and password dialogs for Windows Forms, for .NET 10 on
Windows.

![License: MIT](https://img.shields.io/badge/license-MIT-blue)

[Website](https://robbiblubber.org/en/projects/util/) ·
[Repository](https://github.com/robbiblubber/Robbiblubber.Util.NET) ·
[Issues](https://github.com/robbiblubber/Robbiblubber.Util.NET/issues)


## Quick start

Add a project reference:

```
dotnet add reference ..\Robbiblubber.Util.LanguageModels.Controls\Robbiblubber.Util.LanguageModels.Controls.csproj
```

```csharp
using Robbiblubber.Util.LanguageModels.Controls;

using ModelSettingsWindow dialog = new(configuration);

if(dialog.ShowDialog() == DialogResult.OK)
{
	configuration = dialog.Configuration!;
}
```

**Contents:** [Model selection](#model-selection) · [Passwords and settings](#passwords-and-settings) · [Localization](#localization) · [Related libraries](#related-libraries)


## Overview

The robbiblubber.org Language Models Controls Library provides model selection,
test and password dialogs for Windows Forms. It uses [Language
Models](../Robbiblubber.Util.LanguageModels/readme.md) for configuration and
Spellbook Controls for the themed dialogs. The same dialogs for Eto.Forms are
provided by [Language Models Controls for
Eto.Forms](../Robbiblubber.Util.LanguageModels.Controls.Eto/readme.md).

## Model selection

**`ModelSettingsWindow`** takes a configuration and makes an editable copy.
Read its **`Configuration`** property when the dialog returns `DialogResult.OK`.
The host saves the settings. The dialog
offers field and model choices for Ollama, an OpenAI-compatible API or GitHub
Copilot. **Test Model** sends a short test message through the chosen provider.

With Ollama, **OK** prepares the selected model before the dialog closes: a
local server is started, or installed on Windows, and a missing model is
downloaded. The dialog shows the progress and **Stop** ends the download. If the
preparation fails, the user can go back or accept the settings anyway. The host
does not need to call `PrepareAsync` itself. **Test Model** offers the same
preparation if the model is missing, and tests the model afterwards.

Select **GitHub Copilot** to list the models available to the current
Copilot account. **Sign in with GitHub…** opens the GitHub.com sign-in in
the default browser. The browser sign-in applies to the current
user's Copilot runtime as soon as authorization completes. Choose a specific
model ID to use the same model for subsequent runs. If the account offers
`auto`, selecting it delegates model selection to Copilot.

Several accounts can be signed in at the same time, for example one from work
and one from university. **Account** selects the one that is used;
**Sign in with another account…** adds one. The selection is saved with the
settings of the application and does not change the account of other programs
that use Copilot, such as the Copilot CLI.

**Test Model** uses the current dialog values, so you can test a different
model before accepting it. A successful test means the provider returned
assistant text. To compare translation quality, run the same source passage
through the models with the same target language and instructions.


## Passwords and settings

Use **`ModelSettingsWindow.RequestPassword`** to set a file password or
verify one against an existing file. Pass an asynchronous unlock callback
when opening a protected file. The result is the entered password when
accepted, or `null` on cancellation. The host selects the application's
settings file or the shared one and passes the password to
`ModelConfigurationFile.Read` or `Save`.


## Localization

Supply a lookup function to resolve the dialogs' `llm:` symbols. The
`locale` directory includes English, German, French and Indonesian tables.
Add the tables to the host application's localization sources. The lookup
receives an English fallback for each text.

Applications upgrading from the former combined project should reference
`Robbiblubber.Util.LanguageModels.Controls` for the WinForms dialogs and
use its namespace for the UI types.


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
| [`Robbiblubber.Util.LanguageModels.Controls`](https://github.com/robbiblubber/Robbiblubber.Util.NET/tree/master/Robbiblubber.Util.LanguageModels.Controls) | Language model dialogs for Windows Forms (this library) |
| [`Robbiblubber.Util.LanguageModels.Controls.Eto`](https://github.com/robbiblubber/Robbiblubber.Util.NET/tree/master/Robbiblubber.Util.LanguageModels.Controls.Eto) | Language model dialogs for Eto.Forms |
| [`Robbiblubber.Util.LocalOllama`](https://github.com/robbiblubber/Robbiblubber.Util.NET/tree/master/Robbiblubber.Util.LocalOllama) | Connection to a local Ollama server |


## License

MIT

