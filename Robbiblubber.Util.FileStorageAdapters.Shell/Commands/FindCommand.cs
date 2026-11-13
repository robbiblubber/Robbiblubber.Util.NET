namespace Robbiblubber.Util.FileStorageAdapters.Shell.Commands;

using System.Globalization;



/// <summary>Finds files and directories recursively.</summary>
public sealed class FindCommand: IShellCommand
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // private static methods                                                                                           //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Prints the command usage to the specified writer.</summary>
    /// <param name="output">The writer to which the usage information will be written.</param>
    private static void _PrintUsage(TextWriter output)
    {
        output.WriteLine("Usage: find [options] [paths...]");
    }


    /// <summary>Parses a non-negative depth.</summary>
    /// <param name="value">The string representation of the depth to parse.</param>
    /// <returns>The parsed non-negative depth.</returns>
    private static int _ParseDepth(string value)
    {
        if(!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int depth))
        {
            throw new ArgumentException($"'{value}' is not a valid non-negative depth.");
        }

        return depth;
    }


    /// <summary>Parses the command arguments.</summary>
    /// <param name="args">The command-line arguments to parse.</param>
    /// <returns>The parsed options.</returns>
    private static _Options _ParseArguments(string[] args)
    {
        _Options options = new();
        bool parseOptions = true;

        for(int i = 0; i < args.Length; i++)
        {
            if(parseOptions && args[i] == "--")
            {
                parseOptions = false;
                continue;
            }

            if(parseOptions && args[i] is "--name" or "-name")
            {
                if(++i >= args.Length) { throw new ArgumentException($"Option '{args[i - 1]}' requires a value."); }
                options.Pattern = args[i];
                continue;
            }

            if(parseOptions && args[i].StartsWith("--name=", StringComparison.Ordinal))
            {
                options.Pattern = args[i][7..];
                continue;
            }

            if(parseOptions && args[i] is "--max-depth" or "-maxdepth")
            {
                if(++i >= args.Length) { throw new ArgumentException($"Option '{args[i - 1]}' requires a value."); }
                options.MaxDepth = _ParseDepth(args[i]);
                continue;
            }

            if(parseOptions && args[i].StartsWith("--max-depth=", StringComparison.Ordinal))
            {
                options.MaxDepth = _ParseDepth(args[i][12..]);
                continue;
            }

            if(parseOptions && args[i] is "--files-only" or "-f")
            {
                options.FilesOnly = true;
                continue;
            }

            if(parseOptions && args[i] is "--directories-only" or "-d")
            {
                options.DirectoriesOnly = true;
                continue;
            }

            if(parseOptions && args[i] is "--help" or "-?")
            {
                options.Help = true;
                continue;
            }

            if(parseOptions && args[i].StartsWith("-", StringComparison.Ordinal) && args[i].Length > 1) { throw new ArgumentException($"Unknown option '{args[i]}'."); }
            options.Paths.Add(args[i]);
        }

        if(string.IsNullOrWhiteSpace(options.Pattern)) { throw new ArgumentException("The name pattern must not be empty."); }
        if(options.FilesOnly && options.DirectoriesOnly) { throw new ArgumentException("--files-only and --directories-only cannot be combined."); }

        return options;
    }


    /// <summary>Checks whether an element should be displayed.</summary>
    /// <param name="element">The element to check.</param>
    /// <param name="options">The options to use when checking.</param>
    /// <returns><c>true</c> if the element should be displayed; otherwise, <c>false</c>.</returns>
    private static bool _ShouldDisplay(IElement element, _Options options)
    {
        if(options.FilesOnly) { return element is IFile; }
        if(options.DirectoriesOnly) { return element is IDirectory; }

        return true;
    }


    /// <summary>Checks whether an element name matches the specified pattern.</summary>
    /// <param name="element">The element to check.</param>
    /// <param name="pattern">The pattern to match.</param>
    /// <returns><c>true</c> if the element name matches the pattern; otherwise, <c>false</c>.</returns>
    private static bool _Matches(IElement element, string pattern)
    {
        return System.IO.Enumeration.FileSystemName.MatchesSimpleExpression(pattern, element.Name, ignoreCase: false);
    }


    /// <summary>Orders elements by name.</summary>
    /// <param name="elements">The elements to order.</param>
    /// <returns>The ordered elements.</returns>
    /// <typeparam name="T">The element type to order.</typeparam>
    private static IReadOnlyList<T> _Order<T>(IEnumerable<T> elements) where T: IElement
    {
        return elements.OrderBy(i => i.Name, StringComparer.OrdinalIgnoreCase).ThenBy(i => i.Name, StringComparer.Ordinal).ToArray();
    }


    /// <summary>Prints an attachment-qualified element path.</summary>
    /// <param name="output">The output to write to.</param>
    /// <param name="attachment">The attachment.</param>
    /// <param name="element">The element.</param>
    private static void _PrintElement(TextWriter output, Attachment attachment, IElement element)
    {
        string path = $"{attachment.Name}::{element.Path}";
        if(element is IDirectory && !path.EndsWith("/", StringComparison.Ordinal) && !path.EndsWith("\\", StringComparison.Ordinal)) { path += "/"; }

        output.WriteLine(path);
    }


    /// <summary>Finds matching descendants of a directory.</summary>
    /// <param name="output">The output to write to.</param>
    /// <param name="attachment">The attachment.</param>
    /// <param name="start">The directory to start searching from.</param>
    /// <param name="options">The options to use when searching.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>Returns task that represents the asynchronous operation.</returns>
    private static async Task _FindAsync(TextWriter output, Attachment attachment, IDirectory start, _Options options, CancellationToken cancellationToken)
    {
        Stack<_PendingDirectory> pending = new();
        HashSet<string> visited = new(StringComparer.Ordinal);
        pending.Push(new _PendingDirectory(start, 0));

        while(pending.Count > 0)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _PendingDirectory current = pending.Pop();
            string key = attachment.Name + "\0" + current.Directory.Path;
            if(!visited.Add(key) || current.Depth >= options.MaxDepth) { continue; }

            IReadOnlyList<IElement> elements = _Order(await current.Directory.GetElementsAsync(cancellationToken).ConfigureAwait(false));

            foreach(IElement i in elements)
            {
                if(_Matches(i, options.Pattern) && _ShouldDisplay(i, options)) { _PrintElement(output, attachment, i); }
            }

            foreach(IDirectory i in elements.OfType<IDirectory>().Reverse()) { pending.Push(new _PendingDirectory(i, current.Depth + 1)); }
        }
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // [interface] IShellCommand                                                                                        //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <inheritdoc />
    public string Name
    {
        get { return "find"; }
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

        IEnumerable<string> paths = options.Paths.Count == 0 ? new[] { "." } : options.Paths;

        foreach(string i in paths)
        {
            IReadOnlyList<(Attachment Attachment, IElement Element)> starts =
                await context.ResolveElementsAsync(i, cancellationToken).ConfigureAwait(false);

            foreach((Attachment attachment, IElement element) in starts)
            {
                if(_Matches(element, options.Pattern) && _ShouldDisplay(element, options))
                {
                    _PrintElement(context.Output, attachment, element);
                }

                if(element is IDirectory directory)
                {
                    await _FindAsync(context.Output, attachment, directory, options, cancellationToken).ConfigureAwait(false);
                }
            }
        }

        await context.Output.FlushAsync().ConfigureAwait(false);
    }


    /// <inheritdoc />
    public void PrintHelp(TextWriter? output = null)
    {
        output ??= Console.Out;

        output.WriteLine("Finds files and directories recursively.");
        output.WriteLine();
        _PrintUsage(output);
        output.WriteLine();
        output.WriteLine("Arguments:");
        output.WriteLine("  paths                    Optional starting files, directories, or wildcard paths.");
        output.WriteLine();
        output.WriteLine("Options:");
        output.WriteLine("  -name, --name <pattern>  Matches element names using '*' and '?'; the default is '*'.");
        output.WriteLine("  -f, --files-only         Displays only files.");
        output.WriteLine("  -d, --directories-only   Displays only directories.");
        output.WriteLine("  -maxdepth, --max-depth n Limits traversal to n levels below each starting path.");
        output.WriteLine("  --                       Ends option processing.");
        output.WriteLine("  -?, --help               Displays this help.");
        output.WriteLine();
        output.WriteLine("Results are written as attachment-qualified paths in name order.");
        output.WriteLine("Name matching is case-sensitive and behaves identically for all adapters.");
        output.WriteLine();
        output.WriteLine("Examples:");
        output.WriteLine("  find");
        output.WriteLine("  find Documents --name *.pdf");
        output.WriteLine("  find local::C:/temp -f --max-depth 2");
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

        /// <summary>Gets or sets the name pattern.</summary>
        public string Pattern
        {
            get; set;
        } = "*";


        /// <summary>Gets or sets the maximum traversal depth.</summary>
        public int MaxDepth
        {
            get; set;
        } = int.MaxValue;


        /// <summary>Gets or sets whether to display only files.</summary>
        public bool FilesOnly
        {
            get; set;
        }


        /// <summary>Gets or sets whether to display only directories.</summary>
        public bool DirectoriesOnly
        {
            get; set;
        }


        /// <summary>Gets or sets whether to display the command help.</summary>
        public bool Help
        {
            get; set;
        }


        /// <summary>Gets the list of starting paths.</summary>
        public List<string> Paths
        {
            get;
        } = new();
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // [class] _PendingDirectory                                                                                        //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Contains a directory pending traversal.</summary>
    private sealed class _PendingDirectory
    {
        //////////////////////////////////////////////////////////////////////////////////////////////////////////////////
        // constructors                                                                                                 //
        //////////////////////////////////////////////////////////////////////////////////////////////////////////////////

        /// <summary>Creates a new instance of this class.</summary>
        /// <param name="directory">The directory to traverse.</param>
        /// <param name="depth">The current traversal depth.</param>
        public _PendingDirectory(IDirectory directory, int depth)
        {
            Directory = directory;
            Depth = depth;
        }



        //////////////////////////////////////////////////////////////////////////////////////////////////////////////////
        // public properties                                                                                            //
        //////////////////////////////////////////////////////////////////////////////////////////////////////////////////

        /// <summary>Gets the directory to traverse.</summary>
        public IDirectory Directory
        {
            get;
        }


        /// <summary>Gets the current traversal depth.</summary>
        public int Depth
        {
            get;
        }
    }
}
