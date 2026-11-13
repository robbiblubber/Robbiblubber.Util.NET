namespace Robbiblubber.Util.FileStorageAdapters.Shell.Commands;



/// <summary>Creates empty files that do not exist.</summary>
public sealed class TouchCommand: IShellCommand
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // private static methods                                                                                           //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Prints the command usage to the specified writer.</summary>
    /// <param name="output">The output writer.</param>
    private static void _PrintUsage(TextWriter output)
    {
        output.WriteLine("Usage: touch [options] <file...>");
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

            if(parseOptions && i is "--verbose" or "-v")
            {
                options.Verbose = true;
                continue;
            }

            if(parseOptions && i is "--help" or "-?")
            {
                options.Help = true;
                continue;
            }

            if(parseOptions && i.StartsWith("-", StringComparison.Ordinal) && i.Length > 1) { throw new ArgumentException($"Unknown option '{i}'."); }

            options.Paths.Add(i);
        }

        return options;
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // [interface] IShellCommand                                                                                        //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <inheritdoc />
    public string Name
    {
        get { return "touch"; }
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

        if(options.Paths.Count == 0)
        {
            _PrintUsage(context.Output);
            return;
        }

        foreach(string i in options.Paths)
        {
            (Attachment Attachment, IElement Element)? existing = await context.TryResolveElementAsync(i, cancellationToken).ConfigureAwait(false);

            if(existing?.Element is IDirectory) { throw new InvalidOperationException($"'{i}' is a directory."); }

            if(existing.HasValue)
            {
                if(options.Verbose) { context.Output.WriteLine($"File '{existing.Value.Attachment.Name}::{existing.Value.Element.Path}' already exists."); }
                continue;
            }

            (Attachment attachment, IDirectory parent, string name) = await context.ResolveParentAsync(i, cancellationToken).ConfigureAwait(false);
            using MemoryStream content = new(Array.Empty<byte>(), writable: false);

            IFile file = await parent.CreateFileAsync(name, content, overwrite: false, cancellationToken: cancellationToken).ConfigureAwait(false);

            if(options.Verbose) { context.Output.WriteLine($"Created file '{attachment.Name}::{file.Path}'."); }
        }
    }


    /// <inheritdoc />
    public void PrintHelp(TextWriter? output = null)
    {
        output ??= Console.Out;

        output.WriteLine("Creates empty files that do not exist.");
        output.WriteLine();
        _PrintUsage(output);
        output.WriteLine();
        output.WriteLine("Arguments:");
        output.WriteLine("  file           One or more file paths.");
        output.WriteLine();
        output.WriteLine("Options:");
        output.WriteLine("  -v, --verbose  Displays created and existing files.");
        output.WriteLine("  --              Ends option processing.");
        output.WriteLine("  -?, --help      Displays this help.");
        output.WriteLine();
        output.WriteLine("Existing files are left unchanged. Updating their modification time is not");
        output.WriteLine("supported because storage element timestamps are currently read-only.");
        output.WriteLine();
        output.WriteLine("Examples:");
        output.WriteLine("  touch notes.txt");
        output.WriteLine("  touch local::C:/temp/a.txt sharepoint::Documents/b.txt");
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

        /// <summary>Gets or sets a value indicating whether to display created and existing files.</summary>
        public bool Verbose
        {
            get; set;
        }


        /// <summary>Gets or sets a value indicating whether to display the command help.</summary>
        public bool Help
        {
            get; set;
        }


        /// <summary>Gets the list of file paths.</summary>
        public List<string> Paths
        {
            get;
        } = new();
    }
}
