# robbiblubber.org Language Models Controls Library

The robbiblubber.org Language Models Controls Library provides model
selection, model testing and password dialogs for Windows Forms on .NET 8
and .NET 10. It uses the
[Language Models Library](../Robbiblubber.Util.LanguageModels/readme.md)
for configuration and Spellbook Controls for theming.

The library is part of [Robbiblubber.Util.NET](https://github.com/robbiblubber/Robbiblubber.Util.NET).
For general information see [robbiblubber.org](https://robbiblubber.org/).
Add a project reference to `Robbiblubber.Util.LanguageModels.Controls` in
the Windows Forms application.


## Usage

`ModelSettingsWindow` edits a copy of the supplied configuration. When the
user accepts the dialog, keep the returned draft until the application's
Settings dialog is accepted.

```csharp
using System.Windows.Forms;

using Robbiblubber.Localization;
using Robbiblubber.Spellbook.Controls.Themes;
using Robbiblubber.Util.LanguageModels;
using Robbiblubber.Util.LanguageModels.Controls;

static ModelConfiguration? ConfigureModel(Form owner, ModelConfiguration current)
{
    using ModelSettingsWindow window = new(current, LocalizationExtensions.LookUp);
    ThemeManager.Apply(window);

    return window.ShowDialog(owner) == DialogResult.OK
        ? window.Configuration
        : null;
}
```

The example uses the robbiblubber.org Localization Library. The lookup
callback is optional. The application's Settings dialog owns the enable
switch, file scope and password protection. When Settings is accepted,
prepare the selected model as needed with `ModelConfiguration.PrepareAsync`
and save the draft through `ModelConfigurationFile.Save`. Cancel discards
the draft.


## Provider selection

- **Ollama** shows installed models. For a loopback HTTP server root, the
  dialog also suggests models that can be downloaded when the application
  saves Settings. The model field accepts a manually entered name.
- **OpenAI-compatible API** shows the base address and API key fields and
  requests the provider's model list when the model dropdown is opened.
  The user can also enter a model ID or an Azure deployment name directly.
- **GitHub Copilot** uses an existing Copilot sign-in or opens the GitHub.com
  authorization page through **Sign in with GitHub…**. The dialog lists the
  models available to that account. The sign-in applies to the current
  user's Copilot runtime when browser authorization completes.

**Test Model** sends a short test prompt using the current draft. The
provider and model selection are saved when the host commits Settings.


## Password dialogs

Use `ModelSettingsWindow.RequestPassword` to set a file password or verify
an existing one. Without an `unlock` callback, the dialog asks the user to
enter the new password twice. To unlock an existing file, supply an
asynchronous callback and keep the verified password for the current
Settings session.

```csharp
static string? UnlockModelSettings(Form owner, ModelConfigurationFile file)
{
    return ModelSettingsWindow.RequestPassword(
        owner, Path.GetFileName(file.Path), LocalizationExtensions.LookUp,
        password => Task.Run(() =>
        {
            _ = file.Read(password);
            return true;
        }));
}
```

The method returns null when the user cancels. An incorrect password is
reported in the dialog.


## Language tables

The library provides English, German, French and Indonesian language
tables with the prefix `llm`. The project copies the `locale/llm.*.ltab`
files to the build and publish output. The lookup callback receives the
full symbol, such as `llm:provider`, and the English fallback text.


## Updating from the combined project

The Windows Forms reference and dialog namespace are now
`Robbiblubber.Util.LanguageModels.Controls`. The Controls project owns
`ModelSettingsWindow.cs`, `_ModelPasswordWindow.cs` and the `locale`
directory. Old copies can be removed from the core project after applying
the split.
