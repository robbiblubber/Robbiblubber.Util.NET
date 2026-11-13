namespace Robbiblubber.Util.FileStorageAdapters.Shell.Commands;

using System.Globalization;



/// <summary>Displays or clears the interactive command history.</summary>
public sealed class HistoryCommand: IShellCommand
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // private static methods                                                                                           //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Prints the command usage to the specified writer.</summary>
    /// <param name="output">The output writer.</param>
    private static void _PrintUsage(TextWriter output)
    {
        output.WriteLine("Usage: history [options]");
    }


    /// <summary>Parses a non-negative integer.</summary>
    /// <param name="value">The string value to parse.</param>
    /// <returns>The parsed non-negative integer.</returns>
    private static int _ParseCount(string value)
    {
        if(!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int count)) { throw new ArgumentException($"'{value}' is not a valid non-negative count."); }

        return count;
    }


    /// <summary>Parses the command arguments.</summary>
    /// <param name="args">The command-line arguments.</param>
    /// <returns>The parsed options.</returns>
    private static _Options _ParseArguments(string[] args)
    {
        _Options options = new();

        for(int i = 0; i < args.Length; i++)
        {
            switch(args[i])
            {
                case "--clear":
                case "-c":
                    options.Clear = true;
                    break;

                case "--count":
                case "-n":
                    if(++i >= args.Length) { throw new ArgumentException($"Option '{args[i - 1]}' requires a value."); }
                    options.Count = _ParseCount(args[i]);
                    break;

                case "--help":
                case "-?":
                    options.Help = true;
                    break;

                default:
                    throw new ArgumentException($"Unknown option '{args[i]}'.");
            }
        }

        if(options.Clear && options.Count.HasValue) { throw new ArgumentException("--clear and --count cannot be combined."); }

        return options;
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // [interface] IShellCommand                                                                                        //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <inheritdoc />
    public string Name
    {
        get { return "history"; }
    }


    /// <inheritdoc />
    public async Task ExecuteAsync(ShellContext context, string[] args, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(args);
        cancellationToken.ThrowIfCancellationRequested();

        _Options options = _ParseArguments(args);
        if(options.Help)
        {
            PrintHelp(context.Output);
            return;
        }

        if(options.Clear)
        {
            context.ClearHistory();
            return;
        }

        int start = options.Count.HasValue ? Math.Max(0, context.History.Count - options.Count.Value) : 0;

        for(int i = start; i < context.History.Count; i++)
        {
            context.Output.WriteLine($"{i + 1,6}  {context.History[i]}");
        }

        await context.Output.FlushAsync().ConfigureAwait(false);
    }


    /// <inheritdoc />
    public void PrintHelp(TextWriter? output = null)
    {
        output ??= Console.Out;

        output.WriteLine("Displays or clears the command history of the current interactive session.");
        output.WriteLine();
        _PrintUsage(output);
        output.WriteLine();
        output.WriteLine("Options:");
        output.WriteLine("  -n, --count <count>  Displays only the last number of commands.");
        output.WriteLine("  -c, --clear          Clears the history.");
        output.WriteLine("  -?, --help           Displays this help.");
        output.WriteLine();
        output.WriteLine("Commands executed from startup.rush or another script are not recorded.");
        output.WriteLine();
        output.WriteLine("Examples:");
        output.WriteLine("  history");
        output.WriteLine("  history -n 10");
        output.WriteLine("  history --clear");
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // [class] _Options                                                                                                 //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>This class contains parsed command options.</summary>
    private sealed class _Options
    {
        //////////////////////////////////////////////////////////////////////////////////////////////////////////////////
        // public properties                                                                                            //
        //////////////////////////////////////////////////////////////////////////////////////////////////////////////////

        /// <summary>Gets or sets a value indicating whether the history should be cleared.</summary>
        public bool Clear
        {
            get; set;
        }


        /// <summary>Gets or sets a value indicating whether the help should be displayed.</summary>
        public bool Help
        {
            get; set;
        }


        /// <summary>Gets or sets the number of commands to display.</summary>
        public int? Count
        {
            get; set;
        }
    }
}
