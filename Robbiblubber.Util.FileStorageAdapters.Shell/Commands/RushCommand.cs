namespace Robbiblubber.Util.FileStorageAdapters.Shell.Commands;



/// <summary>Executes a shell script.</summary>
public sealed class RushCommand: IShellCommand
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // private static methods                                                                                           //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Prints the command usage to the specified writer.</summary>
    /// <param name="output">The writer to which the usage information is written.</param>
    private static void _PrintUsage(TextWriter output)
    {
        output.WriteLine("Usage: rush [--] <script>");
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // [interface] IShellCommand                                                                                        //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <inheritdoc />
    public string Name
    {
        get { return "rush"; }
    }


    /// <inheritdoc />
    public async Task ExecuteAsync(ShellContext context, string[] args, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(args);
        cancellationToken.ThrowIfCancellationRequested();

        if(args.Length == 1 && args[0] is "-?" or "--help")
        {
            PrintHelp(context.Output);
            return;
        }

        string? scriptPath = args.Length switch { 1 => args[0], 2 when args[0] == "--" => args[1], _ => null };

        if(scriptPath is null)
        {
            _PrintUsage(context.Output);
            return;
        }

        (Attachment attachment, IElement element) = await context.ResolveElementAsync(scriptPath, cancellationToken).ConfigureAwait(false);

        IFile script = element as IFile ?? throw new FileNotFoundException($"Script '{scriptPath}' is not a file.", scriptPath);

        await ShellInterpreter.ExecuteScriptAsync(context, script, $"{attachment.Name}::{script.Path}", cancellationToken).ConfigureAwait(false);
    }


    /// <inheritdoc />
    public void PrintHelp(TextWriter? output = null)
    {
        output ??= Console.Out;

        output.WriteLine("Executes commands from a script in an attached file system.");
        output.WriteLine();
        _PrintUsage(output);
        output.WriteLine();
        output.WriteLine("Arguments:");
        output.WriteLine("  script         Path of the script in the current or a named attachment.");
        output.WriteLine();
        output.WriteLine("Options:");
        output.WriteLine("  --             Ends option processing for paths beginning with '-'.");
        output.WriteLine("  -?, --help     Displays this help.");
        output.WriteLine();
        output.WriteLine("Scripts contain one shell command per line. Empty lines and comments");
        output.WriteLine("beginning with '#' are ignored. Execution stops at the first error.");
        output.WriteLine();
        output.WriteLine($"A file named '{ShellInterpreter.STARTUP_SCRIPT_FILE_NAME}' in the application directory");
        output.WriteLine("is executed automatically before the first interactive prompt.");
        output.WriteLine();
        output.WriteLine("Examples:");
        output.WriteLine("  rush setup.rush");
        output.WriteLine("  rush sharepoint::Scripts/setup.rush");
    }
}
