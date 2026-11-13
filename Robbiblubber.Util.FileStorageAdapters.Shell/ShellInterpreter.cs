namespace Robbiblubber.Util.FileStorageAdapters.Shell;

using System.Text;



/// <summary>Reads, parses, and executes shell commands.</summary>
public sealed class ShellInterpreter
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // public constants                                                                                                 //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>The startup script file name.</summary>
    public const string STARTUP_SCRIPT_FILE_NAME = "startup.rush";



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // private static members                                                                                           //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>The stack of script keys for the current thread.</summary>
    private static readonly AsyncLocal<string[]?> _ScriptStack = new();



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // private members                                                                                                  //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>The shell context.</summary>
    private readonly ShellContext _Context;

    /// <summary>The reader used for shell input.</summary>
    private readonly TextReader _Input;

    /// <summary>Indicates whether the startup script has been executed.</summary>
    private bool _StartupScriptExecuted;



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // constructors                                                                                                     //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Creates a new instance of this class.</summary>
    /// <param name="context">The shell context.</param>
    /// <param name="input">The reader used for shell input.</param>
    public ShellInterpreter(ShellContext context, TextReader? input = null)
    {
        ArgumentNullException.ThrowIfNull(context);

        _Context = context;
        _Input = input ?? context.Input;
        _Context.Input = _Input;
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // private static methods                                                                                           //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Splits a command line into arguments while preserving quoted paths.</summary>
    /// <param name="commandLine">The command line to tokenize.</param>
    /// <returns>Returns an array of tokens.</returns>
    private static string[] _Tokenize(string commandLine)
    {
        List<string> tokens = new();
        StringBuilder current = new();
        char quote = '\0';
        bool tokenStarted = false;

        for(int k = 0; k < commandLine.Length; k++)
        {
            char i = commandLine[k];

            if(quote != '\0')
            {
                if(i == quote && k + 1 < commandLine.Length && commandLine[k + 1] == quote)
                {
                    current.Append(i);
                    k++;
                }
                else if(i == quote) { quote = '\0'; }
                else { current.Append(i); }

                tokenStarted = true;
                continue;
            }

            if(i == '\\' && k + 1 < commandLine.Length &&
                (char.IsWhiteSpace(commandLine[k + 1]) || commandLine[k + 1] is '\'' or '"'))
            {
                current.Append(commandLine[++k]);
                tokenStarted = true;
            }
            else if(i is '\'' or '"')
            {
                quote = i;
                tokenStarted = true;
            }
            else if(i == '#' && !tokenStarted)
            {
                break;
            }
            else if(char.IsWhiteSpace(i))
            {
                if(!tokenStarted) { continue; }

                tokens.Add(current.ToString());
                current.Clear();
                tokenStarted = false;
            }
            else
            {
                current.Append(i);
                tokenStarted = true;
            }
        }

        if(quote != '\0') { throw new FormatException("The command line contains an unterminated quote."); }
        if(tokenStarted) { tokens.Add(current.ToString()); }

        return tokens.ToArray();
    }


    /// <summary>Formats a token so the normalized history line can be tokenized again.</summary>
    /// <param name="token">The token to format.</param>
    /// <returns>Returns the formatted token.</returns>
    private static string _FormatHistoryToken(string token)
    {
        if(token.Length > 0 && !token.Any(i => char.IsWhiteSpace(i) || i is '\'' or '"' or '#')) { return token; }

        return "\"" + token.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
    }


    /// <summary>Masks password option values before a command is written to history.</summary>
    /// <param name="commandLine">The command line to mask.</param>
    /// <returns>Returns the command line with password values masked.</returns>
    private static string _MaskHistorySecrets(string commandLine)
    {
        bool mayContainPassword = commandLine.Contains("--passwd", StringComparison.OrdinalIgnoreCase) ||
                                  commandLine.Contains("--password", StringComparison.OrdinalIgnoreCase) ||
                                  commandLine.Contains("--passphrase", StringComparison.OrdinalIgnoreCase) ||
                                  commandLine.Contains("--secret", StringComparison.OrdinalIgnoreCase) ||
                                  commandLine.Contains("--certificate-password", StringComparison.OrdinalIgnoreCase);

        string[] tokens;
        try
        {
            tokens = _Tokenize(commandLine);
        }
        catch(FormatException) { return mayContainPassword ? "[command containing a password was not recorded]" : commandLine; }

        for(int i = 0; i < tokens.Length; i++)
        {
            if(string.Equals(tokens[i], "--passwd", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(tokens[i], "--password", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(tokens[i], "--passphrase", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(tokens[i], "--secret", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(tokens[i], "--certificate-password", StringComparison.OrdinalIgnoreCase))
            {
                if(i + 1 < tokens.Length) { tokens[++i] = "<hidden>"; }
                continue;
            }

            if(tokens[i].StartsWith("--passwd=", StringComparison.OrdinalIgnoreCase) ||
               tokens[i].StartsWith("--password=", StringComparison.OrdinalIgnoreCase) ||
               tokens[i].StartsWith("--passphrase=", StringComparison.OrdinalIgnoreCase) ||
               tokens[i].StartsWith("--secret=", StringComparison.OrdinalIgnoreCase) ||
               tokens[i].StartsWith("--certificate-password=", StringComparison.OrdinalIgnoreCase))
            {
                int separator = tokens[i].IndexOf('=');
                tokens[i] = tokens[i][..(separator + 1)] + "<hidden>";
            }
        }

        return string.Join(" ", tokens.Select(_FormatHistoryToken));
    }


    /// <summary>Executes one command line.</summary>
    /// <param name="context">The shell context.</param>
    /// <param name="commandLine">The command line to execute.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>Returns a task that represents the asynchronous operation.</returns>
    private static async Task _ExecuteCommandLineAsync(ShellContext context, string commandLine, CancellationToken cancellationToken)
    {
        string[] tokens = _Tokenize(commandLine);
        if(tokens.Length == 0) { return; }

        IShellCommand command = context.GetCommand(tokens[0]) ?? throw new InvalidOperationException($"Unknown command '{tokens[0]}'.");

        await command.ExecuteAsync(context, tokens[1..], cancellationToken).ConfigureAwait(false);
    }


    /// <summary>Executes commands read from a shell script.</summary>
    /// <param name="context">The shell context.</param>
    /// <param name="reader">The text reader to read commands from.</param>
    /// <param name="scriptName">The name of the script.</param>
    /// <param name="scriptKey">The key of the script.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>Returns a task that represents the asynchronous operation.</returns>
    private static async Task _ExecuteScriptAsync(ShellContext context, TextReader reader, string scriptName, string scriptKey, CancellationToken cancellationToken)
    {
        string[] previousStack = _ScriptStack.Value ?? Array.Empty<string>();

        if(previousStack.Contains(scriptKey, StringComparer.Ordinal)) { throw new InvalidOperationException($"Recursive invocation of script '{scriptName}' is not allowed."); }

        _ScriptStack.Value = previousStack.Append(scriptKey).ToArray();

        try
        {
            int lineNumber = 0;
            string? commandLine;

            while(!context.ExitRequested && (commandLine = await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false)) is not null)
            {
                lineNumber++;

                try
                {
                    await _ExecuteCommandLineAsync(context, commandLine, cancellationToken).ConfigureAwait(false);
                }
                catch(OperationCanceledException) when(cancellationToken.IsCancellationRequested) { throw; }
                catch(Exception ex) { throw new InvalidOperationException($"{scriptName}({lineNumber}): {ex.Message}", ex); }
            }
        }
        finally { _ScriptStack.Value = previousStack.Length == 0 ? null : previousStack; }
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // private methods                                                                                                  //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Executes the startup script if it exists.</summary>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    private async Task _ExecuteStartupScriptAsync(CancellationToken cancellationToken)
    {
        if(_StartupScriptExecuted) { return; }
        _StartupScriptExecuted = true;

        string path = Path.Combine(AppContext.BaseDirectory, STARTUP_SCRIPT_FILE_NAME);
        if(!File.Exists(path)) { return; }

        try
        {
            await ExecuteScriptAsync(_Context, path, cancellationToken).ConfigureAwait(false);
        }
        catch(OperationCanceledException) when(cancellationToken.IsCancellationRequested) { throw; }
        catch(Exception ex) { await _Context.Error.WriteLineAsync(ex.Message).ConfigureAwait(false); }
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // public static methods                                                                                            //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Executes a shell script.</summary>
    /// <param name="context">The shell context.</param>
    /// <param name="scriptPath">The local script file path.</param>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>Returns a task that represents the asynchronous operation.</returns>
    public static async Task ExecuteScriptAsync(ShellContext context, string scriptPath, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentException.ThrowIfNullOrWhiteSpace(scriptPath);

        string fullPath = Path.GetFullPath(scriptPath);
        if(!File.Exists(fullPath)) { throw new FileNotFoundException($"Script '{fullPath}' was not found.", fullPath); }

        string scriptKey = Path.DirectorySeparatorChar == '\\' ? $"local::{fullPath.ToUpperInvariant()}" : $"local::{fullPath}";

        using StreamReader reader = File.OpenText(fullPath);
        await _ExecuteScriptAsync(context, reader, fullPath, scriptKey, cancellationToken).ConfigureAwait(false);
    }


    /// <summary>Executes a shell script stored in an attached file system.</summary>
    /// <param name="context">The shell context.</param>
    /// <param name="script">The script file.</param>
    /// <param name="scriptName">The attachment-qualified script name used in diagnostics.</param>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>Returns a task that represents the asynchronous operation.</returns>
    public static async Task ExecuteScriptAsync(ShellContext context, IFile script, string scriptName, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(script);
        ArgumentException.ThrowIfNullOrWhiteSpace(scriptName);

        await using Stream stream = await script.ReadAsync(cancellationToken).ConfigureAwait(false);
        using StreamReader reader = new(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, bufferSize: 81920, leaveOpen: true);

        await _ExecuteScriptAsync(context, reader, scriptName, $"storage::{scriptName}", cancellationToken).ConfigureAwait(false);
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // public methods                                                                                                   //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Runs a script after executing the startup script.</summary>
    /// <param name="scriptPath">The local script file path.</param>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>Returns a task that represents the asynchronous operation.</returns>
    public async Task RunScriptAsync(string scriptPath, CancellationToken cancellationToken = default)
    {
        await _ExecuteStartupScriptAsync(cancellationToken).ConfigureAwait(false);
        if(_Context.ExitRequested) { return; }

        await ExecuteScriptAsync(_Context, scriptPath, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Runs the interpreter until the shell exits or input ends.</summary>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>Returns a task that represents the asynchronous operation.</returns>
    public async Task RunAsync(CancellationToken cancellationToken = default)
    {
        await _ExecuteStartupScriptAsync(cancellationToken).ConfigureAwait(false);

        while(!_Context.ExitRequested)
        {
            cancellationToken.ThrowIfCancellationRequested();

            _Context.Output.Write(_Context.Prompt);
            _Context.Output.Flush();

            string? commandLine = await _Input.ReadLineAsync(cancellationToken).ConfigureAwait(false);
            if(commandLine is null) { return; }

            bool countCommand = !string.IsNullOrWhiteSpace(commandLine) && !commandLine.TrimStart().StartsWith("#", StringComparison.Ordinal);
            if(countCommand) { _Context._AddHistory(_MaskHistorySecrets(commandLine)); }

            try
            {
                await _ExecuteCommandLineAsync(_Context, commandLine, cancellationToken).ConfigureAwait(false);
            }
            catch(OperationCanceledException) when(cancellationToken.IsCancellationRequested) { throw; }
            catch(Exception ex) { await _Context.Error.WriteLineAsync(ex.Message).ConfigureAwait(false); }
            finally { if(countCommand) { _Context._AdvanceCommandNumber(); } }
        }
    }
}
