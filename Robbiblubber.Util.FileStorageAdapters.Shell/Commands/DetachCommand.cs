namespace Robbiblubber.Util.FileStorageAdapters.Shell.Commands;



/// <summary>Detaches a file system.</summary>
public sealed class DetachCommand: IShellCommand
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // private static methods                                                                                           //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Prints the command usage to the specified writer.</summary>
    /// <param name="output">The writer to which the usage information is written.</param>
    private static void _PrintUsage(TextWriter output)
    {
        output.WriteLine("Usage: detach <name>");
    }


    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // [interface] IShellCommand                                                                                        //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <inheritdoc />
    public string Name
    {
        get { return "detach"; }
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

        if(args.Length != 1)
        {
            _PrintUsage(context.Output);
            return Task.CompletedTask;
        }

        Attachment attachment = context.Detach(args[0]);
        context.Output.WriteLine($"Detached {attachment.Name}.");

        return Task.CompletedTask;
    }


    /// <inheritdoc />
    public void PrintHelp(TextWriter? output = null)
    {
        output ??= Console.Out;

        output.WriteLine("Detaches a file system from the shell.");
        output.WriteLine();
        _PrintUsage(output);
        output.WriteLine();
        output.WriteLine("Arguments:");
        output.WriteLine("  name           Name assigned by attach or specified with 'as'.");
        output.WriteLine();
        output.WriteLine("Options:");
        output.WriteLine("  -?, --help     Displays this help.");
        output.WriteLine();
        output.WriteLine("The attachment containing the current directory cannot be detached.");
        output.WriteLine("Change to a directory in another attachment first.");
        output.WriteLine();
        output.WriteLine("Example:");
        output.WriteLine("  detach data");
    }
}
