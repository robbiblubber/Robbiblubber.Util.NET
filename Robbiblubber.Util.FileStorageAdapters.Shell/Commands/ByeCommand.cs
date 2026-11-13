namespace Robbiblubber.Util.FileStorageAdapters.Shell.Commands;



/// <summary>Terminates the shell.</summary>
public sealed class ByeCommand: IShellCommand
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // private static methods                                                                                           //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Prints the command usage to the specified writer.</summary>
    /// <param name="output">The writer that receives usage information.</param>
    private static void _PrintUsage(TextWriter output)
    {
        output.WriteLine("Usage: bye");
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // [interface] IShellCommand                                                                                        //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <inheritdoc />
    public string Name
    {
        get { return "bye"; }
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

        if(args.Length != 0)
        {
            _PrintUsage(context.Output);
            return Task.CompletedTask;
        }

        context.RequestExit();
        return Task.CompletedTask;
    }


    /// <inheritdoc />
    public void PrintHelp(TextWriter? output = null)
    {
        output ??= Console.Out;

        output.WriteLine("Terminates the shell. A friendlier spelling of 'exit'.");
        output.WriteLine();
        _PrintUsage(output);
        output.WriteLine();
        output.WriteLine("Options:");
        output.WriteLine("  -?, --help     Displays this help.");
        output.WriteLine();
        output.WriteLine("The current command is completed before the shell terminates.");
    }
}
