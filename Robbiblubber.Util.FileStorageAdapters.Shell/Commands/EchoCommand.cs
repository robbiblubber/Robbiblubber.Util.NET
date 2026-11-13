namespace Robbiblubber.Util.FileStorageAdapters.Shell.Commands;



/// <summary>Writes text to the shell output.</summary>
public sealed class EchoCommand: IShellCommand
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // private static methods                                                                                           //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Prints the command usage to the specified writer.</summary>
    /// <param name="output">The writer to print the usage to.</param>
    private static void _PrintUsage(TextWriter output)
    {
        output.WriteLine("Usage: echo [options] [text...]");
    }


    /// <summary>Parses the command arguments.</summary>
    /// <param name="args">The command arguments.</param>
    /// <returns>Returns the parsed options.</returns>
    private static _Options _ParseArguments(string[] args)
    {
        _Options options = new();
        bool parseOptions = true;

        foreach(string i in args)
        {
            if(parseOptions && i == "--")
            {
                parseOptions = false;
                continue;
            }

            if(parseOptions && i is "--no-newline" or "-n")
            {
                options.NoNewline = true;
                continue;
            }

            if(parseOptions && i is "--help" or "-?")
            {
                options.Help = true;
                continue;
            }

            if(parseOptions && i.StartsWith("-", StringComparison.Ordinal) && i.Length > 1)
            {
                throw new ArgumentException($"Unknown option '{i}'.");
            }

            options.Text.Add(i);
        }

        return options;
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // [interface] IShellCommand                                                                                        //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <inheritdoc />
    public string Name
    {
        get { return "echo"; }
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

        string text = string.Join(" ", options.Text);
        if(options.NoNewline) { context.Output.Write(text); }
        else { context.Output.WriteLine(text); }

        await context.Output.FlushAsync().ConfigureAwait(false);
    }


    /// <inheritdoc />
    public void PrintHelp(TextWriter? output = null)
    {
        output ??= Console.Out;

        output.WriteLine("Writes text to the shell output.");
        output.WriteLine();
        _PrintUsage(output);
        output.WriteLine();
        output.WriteLine("Arguments:");
        output.WriteLine("  text                Text to write. Arguments are separated by one space.");
        output.WriteLine();
        output.WriteLine("Options:");
        output.WriteLine("  -n, --no-newline    Does not append a line break.");
        output.WriteLine("  --                    Ends option processing.");
        output.WriteLine("  -?, --help            Displays this help.");
        output.WriteLine();
        output.WriteLine("Use quotes to preserve whitespace within one argument. Wildcards are written");
        output.WriteLine("literally and are not expanded.");
        output.WriteLine();
        output.WriteLine("Examples:");
        output.WriteLine("  echo Hello world");
        output.WriteLine("  echo \"Starting backup...\"");
        output.WriteLine("  echo -- -not-an-option");
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // [class] _Options                                                                                                 //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Contains parsed command options.</summary>
    private sealed class _Options
    {
        //////////////////////////////////////////////////////////////////////////////////////////////////////////////////
        // public properties                                                                                            //
        //////////////////////////////////////////////////////////////////////////////////////////////////////////////////

        /// <summary>Gets or sets a value indicating whether to not append a line break.</summary>
        public bool NoNewline
        {
            get; set;
        }


        /// <summary>Gets or sets a value indicating whether to display the help.</summary>
        public bool Help
        {
            get; set;
        }


        /// <summary>Gets the text to write.</summary>
        public List<string> Text
        {
            get;
        } = new();
    }
}
