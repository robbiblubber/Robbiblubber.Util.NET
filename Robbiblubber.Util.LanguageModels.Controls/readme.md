# robbiblubber.org Language Models Controls Library

The Language Models Controls Library provides model selection, test and
password dialogs for Windows Forms on .NET 8 and .NET 10. It uses
[Language Models](../Robbiblubber.Util.LanguageModels/readme.md) for
configuration and Spellbook Controls for the themed dialogs.

## Model selection

**`ModelSettingsWindow`** takes a configuration and makes an editable copy.
Read its **`Configuration`** property when the dialog returns `DialogResult.OK`.
The host chooses when to prepare the model and save its settings. The dialog
offers field and model choices for Ollama, an OpenAI-compatible API or GitHub
Copilot. **Test Model** sends a short test message through the chosen provider.

Select **GitHub Copilot** to list the models available to the current
Copilot account. **Sign in with GitHub…** opens the GitHub.com sign-in in
the default browser when needed. The browser sign-in applies to the current
user's Copilot runtime as soon as authorization completes. Choose a specific
model ID to use the same model for subsequent runs. If the account offers
`auto`, selecting it delegates model selection to Copilot.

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
