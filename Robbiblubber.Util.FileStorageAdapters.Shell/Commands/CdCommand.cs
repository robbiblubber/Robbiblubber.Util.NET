namespace Robbiblubber.Util.FileStorageAdapters.Shell.Commands;



/// <summary>Changes the current directory.</summary>
public sealed class CdCommand: IShellCommand
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // private static methods                                                                                           //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Prints the command usage to the specified writer.</summary>
    /// <param name="output">The writer that receives usage information.</param>
    private static void _PrintUsage(TextWriter output)
    {
        output.WriteLine("Usage: cd [--] <path>");
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // [interface] IShellCommand                                                                                        //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <inheritdoc />
    public string Name
    {
        get { return "cd"; }
    }


    /// <inheritdoc />
    public async Task ExecuteAsync(ShellContext context,string[] args, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(args);
        cancellationToken.ThrowIfCancellationRequested();

        if(args.Length == 1 && args[0] is "-?" or "--help")
        {
            PrintHelp(context.Output);
            return;
        }

        string? path = args.Length switch
        {
            1 => args[0],
            2 when args[0] == "--" => args[1],
            _ => null
        };

        if(path is null)
        {
            _PrintUsage(context.Output);
            return;
        }

        await context.ChangeDirectoryAsync(path, cancellationToken).ConfigureAwait(false);
    }


    /// <inheritdoc />
    public void PrintHelp(TextWriter? output = null)
    {
        output ??= Console.Out;

        output.WriteLine("Changes the current directory.");
        output.WriteLine();
        _PrintUsage(output);
        output.WriteLine();
        output.WriteLine("Arguments:");
        output.WriteLine("  path           Directory in the current or a named attachment.");
        output.WriteLine();
        output.WriteLine("Options:");
        output.WriteLine("  --             Ends option processing for paths beginning with '-'.");
        output.WriteLine("  -?, --help     Displays this help.");
        output.WriteLine();
        output.WriteLine("Examples:");
        output.WriteLine("  cd Documents");
        output.WriteLine("  cd ..");
        output.WriteLine("  cd local::C:/home");
    }
}
