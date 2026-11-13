namespace Robbiblubber.Util.FileStorageAdapters.Shell.Commands;

using System.Globalization;



/// <summary>Lists files and directories.</summary>
public sealed class LsCommand: IShellCommand
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // private static methods                                                                                           //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Prints the command usage to the specified writer.</summary>
    /// <param name="output">The writer to which the usage information will be written.</param>
    private static void _PrintUsage(TextWriter output)
    {
        output.WriteLine("Usage: ls [options] [targets...]");
    }


    /// <summary>Parses the command arguments.</summary>
    /// <param name="args">The command-line arguments to parse.</param>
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

            if(parseOptions && i.StartsWith("--", StringComparison.Ordinal) && i.Length > 2)
            {
                switch(i)
                {
                    case "--long": options.Long = true; break;
                    case "--human-readable": options.HumanReadable = true; break;
                    case "--reverse": options.Reverse = true; break;
                    case "--time": options.Sort = _SortMode.TIME; break;
                    case "--size": options.Sort = _SortMode.SIZE; break;
                    case "--recursive": options.Recursive = true; break;
                    case "--directory": options.Directory = true; break;
                    case "--unsorted": options.Sort = _SortMode.NONE; break;
                    case "--files-only": options.FilesOnly = true; break;
                    case "--directories-only": options.DirectoriesOnly = true; break;
                    case "--help": options.Help = true; break;
                    default: throw new ArgumentException($"Unknown option '{i}'.");
                }

                continue;
            }

            if(parseOptions && i.Length > 1 && i[0] == '-')
            {
                for(int k = 1; k < i.Length; k++)
                {
                    switch(i[k])
                    {
                        case 'l': options.Long = true; break;
                        case 'h': options.HumanReadable = true; break;
                        case 'r': options.Reverse = true; break;
                        case 't': options.Sort = _SortMode.TIME; break;
                        case 'S': options.Sort = _SortMode.SIZE; break;
                        case 'R': options.Recursive = true; break;
                        case 'd': options.Directory = true; break;
                        case 'U': options.Sort = _SortMode.NONE; break;
                        case '?': options.Help = true; break;
                        default: throw new ArgumentException($"Unknown option '-{i[k]}'.");
                    }
                }

                continue;
            }

            options.Targets.Add(i);
        }

        if(options.FilesOnly && options.DirectoriesOnly) { throw new ArgumentException("--files-only and --directories-only cannot be combined."); }

        return options;
    }


    /// <summary>Resolves explicit and wildcard targets.</summary>
    /// <param name="context">The shell context.</param>
    /// <param name="options">The parsed command options.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>Returns a list of resolved targets.</returns>
    private static async Task<IReadOnlyList<_Target>> _ResolveTargetsAsync(ShellContext context, _Options options, CancellationToken cancellationToken)
    {
        IEnumerable<string> paths = options.Targets;
        if(options.Targets.Count == 0) { paths = new[] { "." }; }
        List<_Target> targets = new();

        foreach(string i in paths)
        {
            IReadOnlyList<(Attachment Attachment, IElement Element)> matches = await context.ResolveElementsAsync(i, cancellationToken).ConfigureAwait(false);

            if(!ShellContext.ContainsWildcards(i))
            {
                foreach((Attachment attachment, IElement element) in matches)
                {
                    targets.Add(new _Target(attachment, element));
                }

                continue;
            }

            Attachment patternAttachment = matches[0].Attachment;
            foreach(IElement k in _OrderElements(matches.Select(i => i.Element), options))
            {
                targets.Add(new _Target(patternAttachment, k));
            }
        }

        return targets;
    }


    /// <summary>Orders a group of elements by name.</summary>
    /// <param name="elements">The elements to order.</param>
    /// <returns>Returns the ordered elements.</returns>
    private static IEnumerable<IElement> _OrderByName(IEnumerable<IElement> elements)
    {
        return elements.OrderBy(i => i.Name, StringComparer.OrdinalIgnoreCase).ThenBy(i => i.Name, StringComparer.Ordinal);
    }


    /// <summary>Orders elements according to the specified options.</summary>
    /// <param name="elements">The elements to order.</param>
    /// <param name="options">The parsed command options.</param>
    /// <returns>Returns the ordered elements.</returns>
    private static IReadOnlyList<IElement> _OrderElements(IEnumerable<IElement> elements, _Options options)
    {
        IElement[] materialized = elements.ToArray();

        if(options.Sort == _SortMode.NONE)
        {
            return options.Reverse ? materialized.Reverse().ToArray() : materialized;
        }

        IEnumerable<IElement> ordered = options.Sort switch
        {
            _SortMode.TIME => materialized.OrderBy(i => i.ModifiedAt.HasValue ? 0 : 1)
                                          .ThenByDescending(i => i.ModifiedAt)
                                          .ThenBy(i => i.Name, StringComparer.OrdinalIgnoreCase)
                                          .ThenBy(i => i.Name, StringComparer.Ordinal),
            _SortMode.SIZE => materialized.OrderByDescending(i => i.Size)
                                          .ThenBy(i => i.Name, StringComparer.OrdinalIgnoreCase)
                                          .ThenBy(i => i.Name, StringComparer.Ordinal),
            _ => _OrderByName(materialized.OfType<IDirectory>()).Concat(_OrderByName(materialized.Where(i => i is not IDirectory)))
        };

        if(options.Reverse) { ordered = ordered.Reverse(); }

        return ordered.ToArray();
    }


    /// <summary>Formats an element size.</summary>
    /// <param name="size">The size of the element.</param>
    /// <param name="humanReadable">Whether to format the size in a human-readable format.</param>
    /// <returns>Returns the formatted size.</returns>
    private static string _FormatSize(long size, bool humanReadable)
    {
        if(!humanReadable) { return size.ToString(CultureInfo.InvariantCulture); }
        if(size < 0) { return size.ToString(CultureInfo.InvariantCulture); }

        string[] units = { "B", "KiB", "MiB", "GiB", "TiB", "PiB" };
        double value = size;
        int unit = 0;

        while(value >= 1024 && unit < units.Length - 1)
        {
            value /= 1024;
            unit++;
        }

        string number = unit == 0 ? size.ToString(CultureInfo.InvariantCulture) : value.ToString("0.#", CultureInfo.InvariantCulture);

        return $"{number} {units[unit]}";
    }


    /// <summary>Checks whether the element should be displayed.</summary>
    /// <param name="element">The element to check.</param>
    /// <param name="options">The parsed command options.</param>
    /// <returns>Returns whether the element should be displayed.</returns>
    private static bool _ShouldDisplay(IElement element, _Options options)
    {
        if(options.FilesOnly) { return element is IFile; }
        if(options.DirectoriesOnly) { return element is IDirectory; }

        return true;
    }


    /// <summary>Formats the display name of an element.</summary>
    /// <param name="element">The element whose name to format.</param>
    /// <returns>Returns the formatted name.</returns>
    private static string _FormatName(IElement element)
    {
        return element is IDirectory && !element.Name.EndsWith("/", StringComparison.Ordinal) ? element.Name + "/" : element.Name;
    }


    /// <summary>Prints an element.</summary>
    /// <param name="context">The shell context.</param>
    /// <param name="element">The element to print.</param>
    /// <param name="options">The parsed command options.</param>
    /// <param name="state">The output state.</param>
    private static void _PrintElement(ShellContext context, IElement element, _Options options, _OutputState state)
    {
        if(!_ShouldDisplay(element, options)) { return; }

        string name = _FormatName(element);
        if(!options.Long)
        {
            context.Output.WriteLine(name);
            state.HasOutput = true;
            return;
        }

        char type = element is IDirectory ? 'd' : '-';
        string size = element is IDirectory ? string.Empty : _FormatSize(element.Size, options.HumanReadable);
        string modified = element.ModifiedAt.HasValue ? element.ModifiedAt.Value.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) : "-";

        context.Output.WriteLine($"{type} {size,12} {modified,16}  {name}");
        state.HasOutput = true;
    }


    /// <summary>Prints a section heading.</summary>
    /// <param name="context">The shell context.</param>
    /// <param name="attachment">The attachment containing the directory.</param>
    /// <param name="directory">The directory whose heading to print.</param>
    /// <param name="state">The output state.</param>
    private static void _PrintHeading(ShellContext context, Attachment attachment, IDirectory directory, _OutputState state)
    {
        if(state.HasOutput) { context.Output.WriteLine(); }
        context.Output.WriteLine($"{attachment.Name}::{directory.Path}:");
        state.HasOutput = true;
    }


    /// <summary>Prints a directory and optionally its descendants.</summary>
    /// <param name="context">The shell context.</param>
    /// <param name="attachment">The attachment containing the directory.</param>
    /// <param name="directory">The directory to print.</param>
    /// <param name="options">The parsed command options.</param>
    /// <param name="heading">Whether to print a heading.</param>
    /// <param name="state">The output state.</param>
    /// <param name="visited">The set of visited directories.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>Returns a task representing the asynchronous operation.</returns>
    private static async Task _PrintDirectoryAsync(ShellContext context, Attachment attachment, IDirectory directory, _Options options, bool heading, _OutputState state, HashSet<string> visited, CancellationToken cancellationToken)
    {
        string key = attachment.Name + "\0" + directory.Path;
        if(!visited.Add(key)) { return; }

        if(heading) { _PrintHeading(context, attachment, directory, state); }

        if(options.Sort == _SortMode.NONE && !options.Reverse)
        {
            List<IDirectory> childDirectories = new();

            await foreach(IElement i in directory.EnumerateElementsAsync(cancellationToken).WithCancellation(cancellationToken).ConfigureAwait(false))
            {
                if(i is IDirectory childDirectory) { childDirectories.Add(childDirectory); }
                _PrintElement(context, i, options, state);
            }

            if(options.Recursive)
            {
                foreach(IDirectory i in childDirectories)
                {
                    await _PrintDirectoryAsync(context, attachment, i, options, true, state, visited, cancellationToken).ConfigureAwait(false);
                }
            }

            return;
        }

        IReadOnlyList<IElement> elements = await directory.GetElementsAsync(cancellationToken).ConfigureAwait(false);
        IReadOnlyList<IElement> ordered = _OrderElements(elements, options);

        foreach(IElement i in ordered) { _PrintElement(context, i, options, state); }

        if(!options.Recursive) { return; }

        foreach(IDirectory i in ordered.OfType<IDirectory>())
        {
            await _PrintDirectoryAsync(context, attachment, i, options, true, state, visited, cancellationToken).ConfigureAwait(false);
        }
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // [interface] IShellCommand                                                                                        //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <inheritdoc />
    public string Name
    {
        get { return "ls"; }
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

        IReadOnlyList<_Target> targets = await _ResolveTargetsAsync(context, options, cancellationToken).ConfigureAwait(false);
        bool headings = targets.Count > 1 || options.Recursive;
        _OutputState state = new();

        foreach(_Target i in targets)
        {
            if(i.Element is IDirectory directory && !options.Directory)
            {
                await _PrintDirectoryAsync(context, i.Attachment, directory, options, headings, state, new HashSet<string>(StringComparer.Ordinal), cancellationToken).ConfigureAwait(false);
            }
            else
            {
                _PrintElement(context, i.Element, options, state);
            }
        }
    }


    /// <inheritdoc />
    public void PrintHelp(TextWriter? output = null)
    {
        output ??= Console.Out;

        output.WriteLine("Lists files and directories.");
        output.WriteLine();
        _PrintUsage(output);
        output.WriteLine();
        output.WriteLine("Arguments:");
        output.WriteLine("  targets                 Optional files, directories, or wildcard paths.");
        output.WriteLine();
        output.WriteLine("Options:");
        output.WriteLine("  -l, --long              Displays size and modification time.");
        output.WriteLine("  -h, --human-readable    Formats sizes using units such as KiB and MiB.");
        output.WriteLine("  -t, --time              Sorts by modification time, newest first.");
        output.WriteLine("  -S, --size              Sorts by size, largest first.");
        output.WriteLine("  -r, --reverse           Reverses the selected sort order.");
        output.WriteLine("  -R, --recursive         Lists subdirectories recursively.");
        output.WriteLine("  -d, --directory         Lists directory targets instead of their contents.");
        output.WriteLine("  -U, --unsorted          Uses the order supplied by the adapter.");
        output.WriteLine("      --files-only        Displays only files.");
        output.WriteLine("      --directories-only  Displays only directories.");
        output.WriteLine("  --                      Ends option processing.");
        output.WriteLine("  -?, --help              Displays this help.");
        output.WriteLine();
        output.WriteLine("Short options can be combined, for example '-lhSr'.");
        output.WriteLine("Wildcards '*' and '?' are supported in the final path component.");
        output.WriteLine();
        output.WriteLine("Examples:");
        output.WriteLine("  ls");
        output.WriteLine("  ls -lh Documents");
        output.WriteLine("  ls local::C:/home sharepoint::Documents");
        output.WriteLine("  ls Documents/*.txt");
        output.WriteLine("  ls -R --files-only");
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // [enum] _SortMode                                                                                                 //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>This enumeration specifies the element sort order.</summary>
    private enum _SortMode: int
    {
        /// <summary>Sorts elements by name.</summary>
        NAME,

        /// <summary>Sorts elements by modification time.</summary>
        TIME,

        /// <summary>Sorts elements by size.</summary>
        SIZE,

        /// <summary>Preserves the original element order.</summary>
        NONE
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

        /// <summary>Gets or sets a value indicating whether to display size and modification time.</summary>
        public bool Long
        {
            get; set;
        }


        /// <summary>Gets or sets a value indicating whether to format sizes using units such as KiB and MiB.</summary>
        public bool HumanReadable
        {
            get; set;
        }


        /// <summary>Gets or sets a value indicating whether to reverse the selected sort order.</summary>
        public bool Reverse
        {
            get; set;
        }


        /// <summary>Gets or sets a value indicating whether to list subdirectories recursively.</summary>
        public bool Recursive
        {
            get; set;
        }


        /// <summary>Gets or sets a value indicating whether to list directory targets instead of their contents.</summary>
        public bool Directory
        {
            get; set;
        }


        /// <summary>Gets or sets a value indicating whether to display only files.</summary>
        public bool FilesOnly
        {
            get; set;
        }


        /// <summary>Gets or sets a value indicating whether to display only directories.</summary>
        public bool DirectoriesOnly
        {
            get; set;
        }


        /// <summary>Gets or sets a value indicating whether to display the help message.</summary>
        public bool Help
        {
            get; set;
        }


        /// <summary>Gets or sets the element sort order.</summary>
        public _SortMode Sort
        {
            get; set;
        } = _SortMode.NAME;


        /// <summary>Gets the list of targets.</summary>
        public List<string> Targets
        {
            get;
        } = new();
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // [class] _Target                                                                                                  //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Contains a resolved listing target.</summary>
    private sealed class _Target
    {
        //////////////////////////////////////////////////////////////////////////////////////////////////////////////////
        // constructors                                                                                                 //
        //////////////////////////////////////////////////////////////////////////////////////////////////////////////////

        /// <summary>Creates a new instance of this class.</summary>
        /// <param name="attachment">The attachment associated with the target.</param>
        /// <param name="element">The element associated with the target.</param>
        public _Target(Attachment attachment, IElement element)
        {
            Attachment = attachment;
            Element = element;
        }



        //////////////////////////////////////////////////////////////////////////////////////////////////////////////////
        // public properties                                                                                            //
        //////////////////////////////////////////////////////////////////////////////////////////////////////////////////

        /// <summary>Gets the attachment associated with the target.</summary>
        public Attachment Attachment
        {
            get;
        }


        /// <summary>Gets the element associated with the target.</summary>
        public IElement Element
        {
            get;
        }
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // [class] _OutputState                                                                                             //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Contains output state shared by listing sections.</summary>
    private sealed class _OutputState
    {
        //////////////////////////////////////////////////////////////////////////////////////////////////////////////////
        // public properties                                                                                            //
        //////////////////////////////////////////////////////////////////////////////////////////////////////////////////

        /// <summary>Gets or sets a value indicating whether the output has been generated.</summary>
        public bool HasOutput
        {
            get; set;
        }
    }
}
