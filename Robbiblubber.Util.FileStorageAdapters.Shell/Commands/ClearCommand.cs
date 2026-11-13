namespace Robbiblubber.Util.FileStorageAdapters.Shell.Commands;



/// <summary>Clears the shell output.</summary>
public sealed class ClearCommand: IShellCommand
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // private static methods                                                                                           //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Prints the command usage to the specified writer.</summary>
    /// <param name="output">The writer that receives usage information.</param>
    private static void _PrintUsage(TextWriter output)
    {
        output.WriteLine("Usage: clear");
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // [interface] IShellCommand                                                                                        //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <inheritdoc />
    public string Name
    {
        get { return "clear"; }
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

        if(args.Length != 0)
        {
            _PrintUsage(context.Output);
            return;
        }

        if(ReferenceEquals(context.Output, Console.Out) && !Console.IsOutputRedirected)
        {
            try
            {
                Console.Clear();
            }
            catch(IOException) { context.Output.Write("\u001b[2J\u001b[H"); }
            catch(PlatformNotSupportedException) { context.Output.Write("\u001b[2J\u001b[H"); }
        }
        else { context.Output.Write("\u001b[2J\u001b[H"); }

        await context.Output.FlushAsync().ConfigureAwait(false);
    }


    /// <inheritdoc />
    public void PrintHelp(TextWriter? output = null)
    {
        output ??= Console.Out;

        output.WriteLine("Clears the shell output.");
        output.WriteLine();
        _PrintUsage(output);
        output.WriteLine();
        output.WriteLine("Options:");
        output.WriteLine("  -?, --help     Displays this help.");
    }
}
