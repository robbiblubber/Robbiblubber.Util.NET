namespace Robbiblubber.Util.FileStorageAdapters.Shell.Commands;



/// <summary>Displays general or command-specific help.</summary>
public sealed class HelpCommand: IShellCommand
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // private static methods                                                                                           //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Prints the command usage to the specified writer.</summary>
    /// <param name="output">The output writer.</param>
    private static void _PrintUsage(TextWriter output)
    {
        output.WriteLine("Usage: help [command]");
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // [interface] IShellCommand                                                                                        //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <inheritdoc />
    public string Name
    {
        get { return "help"; }
    }


    /// <inheritdoc />
    public Task ExecuteAsync(ShellContext context, string[] args, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(args);
        cancellationToken.ThrowIfCancellationRequested();

        if(args.Length == 1 && args[0] is "-?" or "--help")
        {
            PrintHelp(context.Output);
            return Task.CompletedTask;
        }

        if(args.Length == 0)
        {
            context.Output.WriteLine("Available commands:");

            foreach(IShellCommand i in context.Commands.OrderBy(i => i.Name, StringComparer.OrdinalIgnoreCase))
            {
                context.Output.WriteLine($"  {i.Name}");
            }

            context.Output.WriteLine();
            context.Output.WriteLine("Use 'help <command>' for detailed information.");
            context.Output.WriteLine("Quote arguments containing whitespace with single or double quotes.");
            context.Output.WriteLine("Outside quotes, a backslash escapes whitespace or a quote.");
            context.Output.WriteLine("Inside quotes, double the active quote character to include it.");
            context.Output.WriteLine("Path wildcards are expanded even when the argument was quoted.");
            return Task.CompletedTask;
        }

        if(args.Length != 1)
        {
            _PrintUsage(context.Output);
            return Task.CompletedTask;
        }

        IShellCommand command = context.GetCommand(args[0]) ?? throw new ArgumentException($"Unknown command '{args[0]}'.", nameof(args));

        command.PrintHelp(context.Output);
        return Task.CompletedTask;
    }


    /// <inheritdoc />
    public void PrintHelp(TextWriter? output = null)
    {
        output ??= Console.Out;

        output.WriteLine("Displays general or command-specific help.");
        output.WriteLine();
        _PrintUsage(output);
        output.WriteLine();
        output.WriteLine("Arguments:");
        output.WriteLine("  command        Optional command whose detailed help is displayed.");
        output.WriteLine();
        output.WriteLine("Options:");
        output.WriteLine("  -?, --help     Displays this help.");
        output.WriteLine();
        output.WriteLine("Examples:");
        output.WriteLine("  help");
        output.WriteLine("  help attach");
        output.WriteLine("  help ls");
    }
}
