namespace Robbiblubber.Util.FileStorageAdapters.Shell.Commands;



/// <summary>Displays the current attachment and directory.</summary>
public sealed class PwdCommand: IShellCommand
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // private static methods                                                                                           //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Prints the command usage to the specified writer.</summary>
    /// <param name="output">The writer to which the usage information is written.</param>
    private static void _PrintUsage(TextWriter output)
    {
        output.WriteLine("Usage: pwd");
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // [interface] IShellCommand                                                                                        //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <inheritdoc />
    public string Name
    {
        get { return "pwd"; }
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

        Attachment attachment = context.CurrentAttachment ?? throw new InvalidOperationException("No file system is attached.");
        IDirectory directory = context.CurrentDirectory ?? throw new InvalidOperationException("No current directory is available.");

        context.Output.WriteLine($"{attachment.Name}::{directory.Path}");
        return Task.CompletedTask;
    }


    /// <inheritdoc />
    public void PrintHelp(TextWriter? output = null)
    {
        output ??= Console.Out;

        output.WriteLine("Displays the current attachment and directory.");
        output.WriteLine();
        _PrintUsage(output);
        output.WriteLine();
        output.WriteLine("Options:");
        output.WriteLine("  -?, --help     Displays this help.");
        output.WriteLine();
        output.WriteLine("Example:");
        output.WriteLine("  pwd");
    }
}
