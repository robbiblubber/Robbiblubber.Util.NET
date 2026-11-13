namespace Robbiblubber.Util.FileStorageAdapters.Shell.Commands;



/// <summary>Creates directories.</summary>
public sealed class MkdirCommand: IShellCommand
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // private static methods                                                                                           //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Prints the command usage to the specified writer.</summary>
    /// <param name="output">The writer to which to print the usage.</param>
    private static void _PrintUsage(TextWriter output)
    {
        output.WriteLine("Usage: mkdir [options] <directory...>");
    }


    /// <summary>Parses the command arguments.</summary>
    /// <param name="args">The command-line arguments.</param>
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


    /// <summary>Removes optional trailing separators from a creation path.</summary>
    /// <param name="path">The absolute or relative path.</param>
    /// <returns>The path without trailing separators, preserving its root.</returns>
    private static string _TrimTrailingSeparators(string path)
    {
        int attachmentSeparator = path.IndexOf("::", StringComparison.Ordinal);
        string elementPath = attachmentSeparator >= 0 ? path[(attachmentSeparator + 2)..] : path;

        if(elementPath.Length == 3 && char.IsLetter(elementPath[0]) && elementPath[1] == ':' && elementPath[2] is '/' or '\\') { return path; }
        string result = path.TrimEnd('/', '\\');

        return string.IsNullOrEmpty(result) ? path : result;
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // [interface] IShellCommand                                                                                        //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <inheritdoc />
    public string Name
    {
        get { return "mkdir"; }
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
            string path = _TrimTrailingSeparators(i);
            (Attachment Attachment, IElement Element)? existing = await context.TryResolveElementAsync(path, cancellationToken).ConfigureAwait(false);

            if(existing.HasValue) { throw new IOException($"Element '{i}' already exists."); }

            (Attachment attachment, IDirectory parent, string name) = await context.ResolveParentAsync(path, cancellationToken).ConfigureAwait(false);
            IDirectory directory = await parent.CreateDirectoryAsync(name, cancellationToken).ConfigureAwait(false);

            if(options.Verbose) { context.Output.WriteLine($"Created directory '{attachment.Name}::{directory.Path}'."); }
        }
    }


    /// <inheritdoc />
    public void PrintHelp(TextWriter? output = null)
    {
        output ??= Console.Out;

        output.WriteLine("Creates one or more directories.");
        output.WriteLine();
        _PrintUsage(output);
        output.WriteLine();
        output.WriteLine("Arguments:");
        output.WriteLine("  directory      Directory path to create.");
        output.WriteLine();
        output.WriteLine("Options:");
        output.WriteLine("  -v, --verbose  Displays each created directory.");
        output.WriteLine("  --              Ends option processing.");
        output.WriteLine("  -?, --help      Displays this help.");
        output.WriteLine();
        output.WriteLine("Parent directories must already exist.");
        output.WriteLine();
        output.WriteLine("Examples:");
        output.WriteLine("  mkdir archive");
        output.WriteLine("  mkdir local::C:/temp sharepoint::Documents/archive");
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

        /// <summary>Gets or sets a value indicating whether to display each created directory.</summary>
        public bool Verbose
        {
            get; set;
        }


        /// <summary>Gets or sets a value indicating whether to display the command help.</summary>
        public bool Help
        {
            get; set;
        }


        /// <summary>Gets the list of directory paths to create.</summary>
        public List<string> Paths
        {
            get;
        } = new();
    }
}
