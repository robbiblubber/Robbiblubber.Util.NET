# Language Model Configuration Tool

The `llmcfg` command-line tool configures the language model of robbiblubber.org
applications without a GUI: Ollama, OpenAI-compatible APIs and GitHub Copilot.
It edits the same files as the settings dialogs of the
[Language Models Library](../Robbiblubber.Util.LanguageModels/readme.md).

![License: MIT](https://img.shields.io/badge/license-MIT-blue)

[Website](https://robbiblubber.org/en/projects/util/) ·
[Repository](https://github.com/robbiblubber/Robbiblubber.Util.NET) ·
[Issues](https://github.com/robbiblubber/Robbiblubber.Util.NET/issues)


## Quick start

```
llmcfg set --provider ollama --model gemma3:4b
llmcfg prepare
llmcfg test
```

**Contents:** [Scopes](#scopes) · [Commands](#commands) · [Passwords and API keys](#passwords-and-api-keys) · [Examples](#examples)


## Scopes

| Option | File | Used by |
|--------|------|---------|
| (none) | `%LOCALAPPDATA%\robbiblubber.org\LanguageModels\settings.dat` | All applications (shared settings) |
| `--tool <TOOL>`, `-t` | `...\LanguageModels\tools\<tool>.dat` | One tool, e.g. `docw` or `ltab` |
| `--file <FILE>`, `-f` | Any file | An application that keeps its own file |

A tool or application file falls back to the shared settings while it does not
exist. `set` on a missing tool file starts from the shared settings, so only
the differences have to be given. `reset` deletes the file and the shared
settings apply again. Outside Windows, `%LOCALAPPDATA%` is `~/.local/share`.

Tools read their file with
`ModelConfiguration.Load(ModelConfiguration.GetToolFile("docw"))`.


## Commands

| Command | Description |
|---------|-------------|
| `show` | Shows the file, the provider, address, model, API key (masked) and the status (default). |
| `set` | Changes the settings: `--provider` (`ollama`, `openai`, `copilot`), `--address`, `--account`, `--model`, `--key`, `--no-key`, `--password`, `--no-password`. |
| `models` | Lists the models of the provider; `*` marks the selected one, `(download)` models that a local Ollama does not have yet. |
| `accounts` | Lists the GitHub Copilot accounts that are signed in; `*` marks the one that is used. |
| `signin` | Signs in to GitHub Copilot in the browser. Further accounts can be added. |
| `prepare` | Installs and starts a local Ollama and downloads the selected model. |
| `test` | Sends a test message to the model. |
| `password [--remove]` | Sets, changes or removes the password of the file. |
| `reset [--yes]` | Deletes the file; the shared file needs `--yes`. |
| `path` | Prints the file of the scope. |

`--address` sets the Ollama server for Ollama and the API base address for
OpenAI-compatible APIs. `--account` selects a GitHub Copilot account by its user
name; `--account ""` returns to the default account. Exit codes: `0` success, `1` settings not usable or
test failed, `2` error.


## Passwords and API keys

`--key <KEY>` stores an API key; `--key -` asks for it without echo or reads
it from the standard input (`echo %KEY% | llmcfg set --key -`). On Windows the
key is protected for the current user. Outside Windows a key can only be
stored in a password-protected file: add `--password`.

Protected files ask for the password, or read it from `LLMCFG_PASSWORD`. A new
password is asked twice, or read from `LLMCFG_PASSWORD_NEW` when there is no
terminal.


## Examples

```
llmcfg show
llmcfg set -p openai -a https://api.openai.com/v1/ -m gpt-4.1-mini -k - --password
llmcfg --tool docw set --provider copilot --model gpt-5-mini
llmcfg --tool docw set --account octocat
llmcfg --tool docw models
llmcfg --tool docw reset
llmcfg --file "%APPDATA%\robbiblubber.org\Localization Editor\led.models" show
```
