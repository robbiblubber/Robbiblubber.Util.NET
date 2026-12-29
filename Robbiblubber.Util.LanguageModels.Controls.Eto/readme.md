# Language Models Controls Library for Eto.Forms

Model selection, test and password dialogs for Eto.Forms, running on Windows,
Linux and macOS, for .NET 10.

![License: MIT](https://img.shields.io/badge/license-MIT-blue)

[Website](https://robbiblubber.org/en/projects/util/) ·
[Repository](https://github.com/robbiblubber/Robbiblubber.Util.NET) ·
[Issues](https://github.com/robbiblubber/Robbiblubber.Util.NET/issues)


## Quick start

Add a project reference:

```
dotnet add reference ..\Robbiblubber.Util.LanguageModels.Controls.Eto\Robbiblubber.Util.LanguageModels.Controls.Eto.csproj
```

```csharp
using Robbiblubber.Util.LanguageModels.Controls;

using ModelSettingsWindow dialog = new(configuration, Locale.LookUp);

if(dialog.ShowModal(this) == DialogResult.Ok)
{
	configuration = dialog.Configuration!;
}
```

**Contents:** [Model selection](#model-selection) · [Passwords and settings](#passwords-and-settings) · [Themes](#themes) · [Localization](#localization) · [Related libraries](#related-libraries)


## Overview

The robbiblubber.org Language Models Controls Library for Eto.Forms provides
the model selection, test and password dialogs of the
[Language Models Controls Library](../Robbiblubber.Util.LanguageModels.Controls/readme.md)
for Eto.Forms, so they run on Windows, Linux and macOS. It uses
[Language Models](../Robbiblubber.Util.LanguageModels/readme.md) for
configuration and the Spellbook Controls Library for Eto.Forms for the themed
dialogs.

The types have the same names and the same namespace
(`Robbiblubber.Util.LanguageModels.Controls`) as in the Windows Forms library.
An application references one of the two libraries, not both.

The library contains no platform-dependent code; the application references the
Spellbook platform library for its Eto platform
(`Robbiblubber.Spellbook.Controls.Eto.Wpf`, `.Gtk` or `.Mac`).

## Model selection

**`ModelSettingsWindow`** is a `Dialog<DialogResult>`. It takes a configuration
and makes an editable copy. Show it with `ShowModal` and read its
**`Configuration`** property when the dialog returns `DialogResult.Ok`. The
host saves the settings. The dialog offers
field and model choices for Ollama, an OpenAI-compatible API or GitHub Copilot,
and shows only the fields that the selected provider needs. **Test Model**
sends a short test message through the chosen provider, with the current values
of the dialog, so a model can be tested before it is accepted.

```csharp
using ModelSettingsWindow dialog = new(configuration, Locale.LookUp);
if(dialog.ShowModal(this) == DialogResult.Ok)
{
	configuration = dialog.Configuration!;
	settingsFile.Save(configuration, password);      // settingsFile: ModelConfigurationFile
}
```

With Ollama, **OK** prepares the selected model before the dialog closes: a
local server is started, or installed on Windows, and a missing model is
downloaded. The dialog shows the progress and **Stop** ends the download. If the
preparation fails, the user can go back or accept the settings anyway. The host
does not need to call `PrepareAsync` itself. **Test Model** offers the same
preparation if the model is missing, and tests the model afterwards.

Select **GitHub Copilot** to list the models available to the current Copilot
account. **Sign in with GitHub…** opens the GitHub.com sign-in in the default
browser. Choose a specific model ID to use the same model for
subsequent runs. If the account offers `auto`, selecting it delegates model
selection to Copilot.

Several accounts can be signed in at the same time, for example one from work
and one from university. **Account** selects the one that is used;
**Sign in with another account…** adds one. The selection is saved with the
settings of the application and does not change the account of other programs
that use Copilot, such as the Copilot CLI.

The model list of an API provider is loaded when the list is opened for the
first time. Closing the dialog cancels a running test or load.


## Passwords and settings

Use **`ModelSettingsWindow.RequestPassword`** to set a file password or verify
one against an existing file. Pass the owner control, or `null` for none, and
an asynchronous unlock callback when opening a protected file. Without a
callback, the dialog asks for a new password twice and shows its strength. The
result is the entered password when accepted, or `null` on cancellation. The
host selects the application's settings file or the shared one and passes the
password to `ModelConfigurationFile.Read` or `Save`.

```csharp
string? password = ModelSettingsWindow.RequestPassword(this, fileName, Locale.LookUp,
                                                       async p => await TryUnlockAsync(p));
```


## Themes

The dialogs apply the current Spellbook theme when they are created. Load the
platform library of the Spellbook Controls Library for Eto.Forms in the
application, so that the dialogs get the platform's accessibility, key handling
and right-to-left support.


## Localization

The constructor and `RequestPassword` take an optional lookup function that
resolves the dialogs' `llm:` symbols; it receives the symbol and an English
fallback for each text. The library uses the language tables of the Windows
Forms library (English, German, French and Indonesian), which the build copies
to the `locale` directory of the application. Add this directory to the
localization sources of the application.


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
| [`Robbiblubber.Util.LanguageModels.Controls.Eto`](https://github.com/robbiblubber/Robbiblubber.Util.NET/tree/master/Robbiblubber.Util.LanguageModels.Controls.Eto) | Language model dialogs for Eto.Forms (this library) |
| [`Robbiblubber.Util.LocalOllama`](https://github.com/robbiblubber/Robbiblubber.Util.NET/tree/master/Robbiblubber.Util.LocalOllama) | Connection to a local Ollama server |


## License

MIT

