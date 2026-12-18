# Universal Shell

The `rush` command line and script runner for file storage adapters: one set of
commands for local, FTP, SSH/SFTP and SharePoint file systems. Built on .NET 10.

[![License: MIT](https://img.shields.io/badge/license-MIT-blue)](https://github.com/robbiblubber/Robbiblubber.Util.NET/blob/master/Robbiblubber.Util.FileStorageAdapters.Shell/license.txt)

[Website](https://robbiblubber.org/en/projects/util/) ·
[Repository](https://github.com/robbiblubber/Robbiblubber.Util.NET) ·
[Issues](https://github.com/robbiblubber/Robbiblubber.Util.NET/issues)


## Quick start

Build the project and start the shell:

```
dotnet run --project Robbiblubber.Util.FileStorageAdapters.Shell
```

Then start a session or run a script:

```text
rush
rush transfer.rush
rush --help
```

**Contents:** [Starting the Shell](#starting-the-shell) · [Attaching File Systems](#attaching-file-systems) · [Paths and Navigation](#paths-and-navigation) · [Commands](#commands) · [Copying and Moving](#copying-and-moving) · [Opening Files](#opening-files) · [Persisted Attachment Configurations](#persisted-attachment-configurations) · [Scripts](#scripts) · [Prompt](#prompt) · [Extending the Shell](#extending-the-shell) · [Related libraries](#related-libraries)


## Overview

The robbiblubber.org Universal Shell (`rush`) provides an interactive command
line and script runner for the FileStorageAdapters Library. Files and
directories in different storage systems can be accessed through the same
commands and transferred between named attachments.

Local file systems, FTP/FTPS servers, SSH and SFTP servers, and SharePoint Online
document libraries are supported through their respective adapter libraries.
The available adapters depend on the libraries deployed with the shell.

## Starting the Shell

The following examples use `rush` as the executable name:

```text
rush
rush transfer.rush
rush --help
```

Without an argument, the application starts an interactive session. With a
script path, it executes that local script and terminates. Relative command-line
script paths are resolved against the process's current working directory.

Inside the shell, use `help` to list the available commands, `help <command>`
for command details, or `<command> --help`. Commands also support `-?` for help.
Use `exit` or `bye` to end the session. Ctrl+C requests cancellation and ends
the session; it does not merely cancel one command and return to the prompt.


## Attaching File Systems

```text
attach <adapter> [arguments...] [as <name>]
attach <adapter> --help
attach --list
```

An attachment gives an adapter instance and its initial directory a name. The
first attachment becomes current automatically. Adding another attachment does
not change the current directory; use `cd` to switch to it.

| Adapter key | Storage system | Adapter library |
| --- | --- | --- |
| `lfs` | Local file system | `Robbiblubber.Util.FileStorageAdapters.LocalFileSystem` |
| `ftp` | FTP and FTPS | `Robbiblubber.Util.FileStorageAdapters.Ftp` |
| `ssh` | Remote POSIX file system through SSH commands | `Robbiblubber.Util.FileStorageAdapters.Ssh` |
| `sftp` | SSH File Transfer Protocol | `Robbiblubber.Util.FileStorageAdapters.Ssh` |
| `sp` | SharePoint Online document library | `Robbiblubber.Util.FileStorageAdapters.SharePoint` |

For example:

```text
attach lfs "C:/Data" as local
attach ftp ftp.example.org --login as files
attach sp https://tenant.sharepoint.com/sites/project --tenant TENANT-ID --client APPLICATION-ID as project
attach --list
cd project::
```

The local directory must already exist; on Unix-like systems, use a native
path such as `/home/alex/data`. Remote authentication, connection settings,
and access requirements are described by each adapter's README and
`attach <adapter> --help`.

Without `as <name>`, the adapter key is used as the name. Further attachments
of the same type receive numeric suffixes, such as `ftp2` and `ftp3`.

```text
detach files
```

The current attachment cannot be detached. Change to another attachment first.
Adapters supporting disposal are disposed when detached or when the shell
context is closed.


## Paths and Navigation

Paths can address the current attachment or explicitly name an attachment:

| Path | Resolution |
| --- | --- |
| `report.txt` | Relative to the current directory |
| `../report.txt` | Relative to the current directory's parent |
| `/reports/report.txt` | Absolute path within the current adapter's root |
| `files::reports/report.txt` | Relative to the `files` attachment's initial directory |
| `files::/reports/report.txt` | Absolute path within the `files` adapter's root |
| `files::` | The `files` attachment's initial directory |

The explicit `name::` form starts from that attachment's initial directory,
even when it names the current attachment. It does not use a remembered current
directory for each attachment.

```text
cd local::
pwd
ls
cd reports
cd ..
```

An initial directory is a starting point, not a sandbox. Navigation is limited
by the adapter's root and the account's permissions. For SharePoint, the root
is the selected document library. The local adapter also accepts native
absolute paths such as `local::C:/Data/reports`.

Quote arguments containing spaces with single or double quotes. Inside a
quoted argument, double the active quote character to include it literally.
Outside quotes, a backslash can escape whitespace or a quote.

Commands that support wildcard paths accept `*` and `?` in the final path
component, such as `reports/*.pdf`. Quoting a wildcard path does not disable
expansion. Use `--` where supported to end option processing for names beginning
with `-`.


## Commands

| Command | Purpose and common options |
| --- | --- |
| `attach` | Create, list, save, or restore attachments |
| `detach <name>` | Remove an attachment |
| `cd <path>` | Change the current directory or attachment |
| `pwd` | Display the current location |
| `ls [paths...]` | List elements; `-l` details, `-h` readable sizes, `-R` recursion |
| `cp <source...> <destination>` | Copy; `-r` directories, `-f` overwrite, `-v` progress |
| `mv <source...> <destination>` | Move or rename; `-f` overwrite, `-v` progress |
| `mkdir <directory...>` | Create directories; parent directories must exist |
| `rm <target...>` | Delete; `-r` directories, `-f` ignore missing targets |
| `touch <file...>` | Create empty files; existing files remain unchanged |
| `cat <file...>` | Display text; `-n` numbers lines |
| `head <file...>` | Display the first lines; `-n <count>`, default 10 |
| `tail <file...>` | Display the last lines; `-n <count>`, default 10 |
| `find [paths...]` | Search recursively; `--name`, `--files-only`, `--max-depth` |
| `stat <path...>` | Display element metadata |
| `open <file>` | Open a file with its associated desktop application |
| `echo [text...]` | Display text; `-n` omits the final newline |
| `history` | Display session history; `-n <count>`, `--clear` |
| `prompt` | Display or change the persisted prompt template |
| `rush <script>` | Execute a script from an attached file system |
| `clear` | Clear the shell output |
| `help [command]` | Display general or command-specific help |
| `exit`, `bye` | End the shell session |

`find --name` uses case-sensitive matching. Other adapter-based name filters
can follow different case rules. Metadata availability also depends on the
adapter; calculating a directory's size can require recursive access.

Text commands read UTF-8 with automatic byte-order-mark detection. `tail`
reads the complete stream, including for remote files. `touch` does not update
an existing file's timestamps.


## Copying and Moving

```text
cp local::reports/report.pdf project::/incoming/
cp -rv local::reports files::/backup/
cp -fv local::reports/*.pdf project::/incoming/
mv local::draft.txt local::final.txt
```

These examples assume the source paths and destination directories exist.
If the destination is an existing directory, the source is placed inside it
under its original name. Otherwise, the final destination component becomes
the new name. Multiple sources require an existing destination directory.
Wildcards are accepted in source paths, not destination paths.

`cp` requires `-r` for directories. Existing elements are not overwritten unless
`-f` is specified. When a directory copy merges into an existing directory of
the same name, unrelated destination files remain present.

Cross-adapter transfers use streams and recursive directory operations.
Cross-adapter moves copy before deleting the source and are not atomic. A
failed or cancelled transfer can leave a partial destination. Provider-specific
metadata, permissions, and version history are not guaranteed to be preserved.

`rm` requires `-r` to delete directories. Its `-f` option ignores missing targets;
it does not disable protections for attachment entries, the current directory,
or its ancestors. `mv` also refuses to move these protected locations.


## Opening Files

```text
open local::report.pdf
open project::/reports/report.pdf
```

Files with directly accessible local paths are opened in place. Remote files
are downloaded to a unique location under the system temporary directory and
opened there. Changes to that temporary copy are not uploaded automatically.
A desktop environment and an application registered for the file type are
required.


## Persisted Attachment Configurations

The current attachment can be saved and restored with:

```text
attach --save|-s [--password <password>] <path>
attach --file|-f [--password <password>] <path> [as <name>]
```

Configuration paths use the same attachment-aware resolution as other commands.
For example, switch to the attachment to save, then write its configuration into
an existing directory on a local attachment:

```text
cd project::
attach --save --password CONFIG-PASSWORD local::configs/project.sec
attach --file --password CONFIG-PASSWORD local::configs/project.sec as restored
```

Without `--password`, configurations are saved as JSON and can contain
credentials in plain text. With `--password`, the complete configuration is
encrypted. When loading without that option, non-JSON-object content causes a
password prompt with hidden input.

The JSON `adapter` discriminator selects the concrete `AttachConfig`
implementation. Saving a configuration requires an adapter that supports
serializable attachment settings. Referenced certificate or private-key files
must remain available when restoring it.

Recognized password, secret, and passphrase options are masked in interactive
history. This does not remove credentials from script files or configuration
files. Script commands are not added to interactive history.


## Scripts

A script contains one shell command per line. Empty lines and comments
beginning with `#` are ignored. Scripts use the same commands and attachment
state as interactive input; this interpreter does not provide general-purpose
shell pipelines, redirection, or variable expansion.

```text
# transfer.rush -- requires C:/Data/reports to exist
attach lfs "C:/Data" as local
attach --file local::configs/project.sec as project
cp -rv local::reports project::/
echo "Transfer complete."
```

The encrypted configuration in this example prompts for its password. For
unattended use, configure authentication and configuration loading so that no
interactive input is required.

At application startup, `rush transfer.rush` reads a local script. Inside an
existing session, `rush project::/scripts/task.rush` reads a script through the
named attachment. Relative file-operation paths inside either script use the
shell's current directory, not automatically the script's directory.

`startup.rush`, when present in the application directory, runs once before
interactive input or the command-line script. An exception stops the affected
script and reports its name and line number. Startup-script exceptions are
reported, after which normal startup continues. Some commands report invalid
usage without throwing; scripts do not treat every diagnostic as a failure.
Recursive invocation of the same recognized script is rejected.


## Prompt

```text
prompt "<$a>::<$cur> [<$n>]> "
prompt
prompt --default
```

| Token | Value |
| --- | --- |
| `<$a>` | Current attachment name |
| `<$cur>` | Current directory path |
| `<$n>` | Current command number |

The prompt template is persisted and restored on subsequent starts. Quote the
template to preserve its spacing; a separating space is appended automatically
when necessary. `prompt --default` restores the standard template.


## Extending the Shell

The shell discovers concrete `IAttacher` and `IShellCommand` implementations
from the application directory. Deploy adapter libraries and their dependencies
with the shell to make their attachers available. Extensions need a constructor
that can be called without arguments and unique adapter keys or command names.

Custom commands implement `IShellCommand`. Adapters supporting saved
configurations implement `IConfigurableAttacher` and register their concrete
`AttachConfig` factory. `ShellContext` manages attachments, path resolution,
input/output, and resource lifetime; `ShellInterpreter` executes interactive
input and scripts.


## Related libraries

| Library | Purpose |
|---------|---------|
| [`Robbiblubber.Util.ConsoleToolkit`](https://www.nuget.org/packages/Robbiblubber.Util.ConsoleToolkit) | Progress bar and spinner for console applications |
| [`Robbiblubber.Util.FileStorageAdapters`](https://www.nuget.org/packages/Robbiblubber.Util.FileStorageAdapters) | Common API for file-oriented storage systems |
| [`Robbiblubber.Util.FileStorageAdapters.LocalFileSystem`](https://www.nuget.org/packages/Robbiblubber.Util.FileStorageAdapters.LocalFileSystem) | Local file system adapter |
| [`Robbiblubber.Util.FileStorageAdapters.Ftp`](https://www.nuget.org/packages/Robbiblubber.Util.FileStorageAdapters.Ftp) | FTP and FTPS adapter |
| [`Robbiblubber.Util.FileStorageAdapters.Ssh`](https://www.nuget.org/packages/Robbiblubber.Util.FileStorageAdapters.Ssh) | SSH and SFTP adapters |
| [`Robbiblubber.Util.FileStorageAdapters.SharePoint`](https://www.nuget.org/packages/Robbiblubber.Util.FileStorageAdapters.SharePoint) | SharePoint Online adapter |
| [`Robbiblubber.Util.FileStorageAdapters.Shell`](https://github.com/robbiblubber/Robbiblubber.Util.NET/tree/master/Robbiblubber.Util.FileStorageAdapters.Shell) | Universal shell (`rush`) for file storage adapters (this library) |
| [`Robbiblubber.Util.PdfText`](https://www.nuget.org/packages/Robbiblubber.Util.PdfText) | PDF text extraction with OCR support |
| [`Robbiblubber.Util.PdfText.Cli`](https://github.com/robbiblubber/Robbiblubber.Util.NET/tree/master/Robbiblubber.Util.PdfText.Cli) | Command-line tool (`xpdf`) for PDF text extraction |
| [`Robbiblubber.Util.LanguageModels`](https://github.com/robbiblubber/Robbiblubber.Util.NET/tree/master/Robbiblubber.Util.LanguageModels) | Language model configuration, chat clients and model testing |
| [`Robbiblubber.Util.LanguageModels.Controls`](https://github.com/robbiblubber/Robbiblubber.Util.NET/tree/master/Robbiblubber.Util.LanguageModels.Controls) | Language model dialogs for Windows Forms |
| [`Robbiblubber.Util.LanguageModels.Controls.Eto`](https://github.com/robbiblubber/Robbiblubber.Util.NET/tree/master/Robbiblubber.Util.LanguageModels.Controls.Eto) | Language model dialogs for Eto.Forms |
| [`Robbiblubber.Util.LocalOllama`](https://github.com/robbiblubber/Robbiblubber.Util.NET/tree/master/Robbiblubber.Util.LocalOllama) | Connection to a local Ollama server |


## License

[MIT](https://github.com/robbiblubber/Robbiblubber.Util.NET/blob/master/Robbiblubber.Util.FileStorageAdapters.Shell/license.txt)

