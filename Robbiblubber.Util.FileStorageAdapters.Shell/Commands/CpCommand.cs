namespace Robbiblubber.Util.FileStorageAdapters.Shell.Commands;



/// <summary>Copies files and directories.</summary>
public sealed class CpCommand: IShellCommand
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // private static methods                                                                                           //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Prints the command usage to the specified writer.</summary>
    /// <param name="output">The writer to which the usage information will be written.</param>
    private static void _PrintUsage(TextWriter output)
    {
        output.WriteLine("Usage: cp [options] <source...> <destination>");
    }


    /// <summary>Parses the command arguments.</summary>
    /// <param name="args">The command-line arguments to parse.</param>
    /// <returns>The parsed options.</returns>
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
                    case "--recursive": options.Recursive = true; break;
                    case "--force": options.Force = true; break;
                    case "--verbose": options.Verbose = true; break;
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
                        case 'r': options.Recursive = true; break;
                        case 'f': options.Force = true; break;
                        case 'v': options.Verbose = true; break;
                        case '?': options.Help = true; break;
                        default: throw new ArgumentException($"Unknown option '-{i[k]}'.");
                    }
                }

                continue;
            }

            options.Paths.Add(i);
        }

        return options;
    }


    /// <summary>Checks whether the path ends with a directory separator.</summary>
    /// <param name="path">The path to check.</param>
    /// <returns><c>true</c> if the path ends with a directory separator; otherwise, <c>false</c>.</returns>
    private static bool _EndsWithDirectorySeparator(string path)
    {
        return path.EndsWith("/", StringComparison.Ordinal) || path.EndsWith("\\", StringComparison.Ordinal);
    }


    /// <summary>Checks whether two elements identify the same attachment element.</summary>
    /// <param name="sourceAttachment">The source attachment.</param>
    /// <param name="source">The source element.</param>
    /// <param name="destinationAttachment">The destination attachment.</param>
    /// <param name="destination">The destination element.</param>
    /// <returns><c>true</c> if the elements identify the same attachment element; otherwise, <c>false</c>.</returns>
    private static bool _IsSameElement(Attachment sourceAttachment, IElement source, Attachment destinationAttachment, IElement destination)
    {
        if(!ReferenceEquals(sourceAttachment, destinationAttachment)) { return false; }
        if(ReferenceEquals(source, destination)) { return true; }

        return string.Equals(source.Path, destination.Path, StringComparison.Ordinal);
    }


    /// <summary>Copies a source into a destination directory.</summary>
    /// <param name="context">The shell context.</param>
    /// <param name="source">The source to copy.</param>
    /// <param name="destinationAttachment">The destination attachment.</param>
    /// <param name="destinationDirectory">The destination directory.</param>
    /// <param name="destinationName">The name of the destination element.</param>
    /// <param name="options">The copy options.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>The copied element.</returns>
    private static async Task<IElement> _CopyAsync(ShellContext context, _Source source, Attachment destinationAttachment, IDirectory destinationDirectory, string destinationName, _Options options, CancellationToken cancellationToken)
    {
        IElement? existing = await destinationDirectory.TryGetElementAsync(destinationName, cancellationToken).ConfigureAwait(false);

        if(existing is not null && _IsSameElement(source.Attachment, source.Element, destinationAttachment, existing)) { throw new InvalidOperationException("Source and destination are the same element."); }

        IElement result = await source.Element.CopyToAsync(destinationDirectory, destinationName, options.Force, cancellationToken).ConfigureAwait(false);

        if(options.Verbose)
        {
            string sourcePath = $"{source.Attachment.Name}::{source.Element.Path}";
            string destinationPath = $"{destinationAttachment.Name}::{result.Path}";
            context.Output.WriteLine($"'{sourcePath}' -> '{destinationPath}'");
        }

        return result;
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // [interface] IShellCommand                                                                                        //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <inheritdoc />
    public string Name
    {
        get { return "cp"; }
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

        if(options.Paths.Count < 2)
        {
            _PrintUsage(context.Output);
            return;
        }

        string destinationPath = options.Paths[^1];
        if(ShellContext.ContainsWildcards(destinationPath))
        {
            throw new ArgumentException("Wildcards are not allowed in the destination path.", nameof(args));
        }

        List<_Source> sources = new();

        foreach(string i in options.Paths.Take(options.Paths.Count - 1))
        {
            IReadOnlyList<(Attachment Attachment, IElement Element)> matches = await context.ResolveElementsAsync(i, cancellationToken).ConfigureAwait(false);

            foreach((Attachment attachment, IElement element) in matches)
            {
                if(element is IDirectory && !options.Recursive)
                {
                    throw new InvalidOperationException($"'{attachment.Name}::{element.Path}' is a directory. Use --recursive to copy directories.");
                }

                sources.Add(new _Source(attachment, element));
            }
        }

        (Attachment Attachment, IElement Element)? destination = await context.TryResolveElementAsync(destinationPath, cancellationToken).ConfigureAwait(false);

        if(sources.Count > 1)
        {
            if(destination?.Element is not IDirectory destinationDirectory) { throw new DirectoryNotFoundException("The destination must be an existing directory when copying multiple sources."); }

            foreach(_Source i in sources)
            {
                await _CopyAsync(context, i, destination.Value.Attachment, destinationDirectory, i.Element.Name, options, cancellationToken).ConfigureAwait(false);
            }
            return;
        }

        _Source source = sources[0];
        if(destination?.Element is IDirectory existingDirectory)
        {
            await _CopyAsync(context, source, destination.Value.Attachment, existingDirectory, source.Element.Name, options, cancellationToken).ConfigureAwait(false);
            return;
        }

        if(destination.HasValue)
        {
            IDirectory destinationParent = destination.Value.Element.Parent ?? throw new InvalidOperationException("The destination element does not have a parent directory.");

            await _CopyAsync(context, source, destination.Value.Attachment, destinationParent, destination.Value.Element.Name, options, cancellationToken).ConfigureAwait(false);
            return;
        }

        if(_EndsWithDirectorySeparator(destinationPath)) { throw new DirectoryNotFoundException($"Destination directory '{destinationPath}' was not found."); }

        (Attachment parentAttachment, IDirectory parentDirectory, string destinationName) = await context.ResolveParentAsync(destinationPath, cancellationToken).ConfigureAwait(false);

        await _CopyAsync(context, source, parentAttachment, parentDirectory, destinationName, options, cancellationToken).ConfigureAwait(false);
    }


    /// <inheritdoc />
    public void PrintHelp(TextWriter? output = null)
    {
        output ??= Console.Out;

        output.WriteLine("Copies files and directories, including between attachments.");
        output.WriteLine();
        _PrintUsage(output);
        output.WriteLine();
        output.WriteLine("Arguments:");
        output.WriteLine("  source         One or more existing files or directories.");
        output.WriteLine("  destination    Existing directory or destination path and name.");
        output.WriteLine();
        output.WriteLine("Options:");
        output.WriteLine("  -r, --recursive  Copies directories and their contents.");
        output.WriteLine("  -f, --force      Overwrites existing destination elements.");
        output.WriteLine("  -v, --verbose    Displays each completed source copy.");
        output.WriteLine("  --                Ends option processing.");
        output.WriteLine("  -?, --help        Displays this help.");
        output.WriteLine();
        output.WriteLine("If the destination is an existing directory, each source is copied into it");
        output.WriteLine("using its original name. Otherwise, the final path component becomes the");
        output.WriteLine("new name. Multiple sources require an existing destination directory.");
        output.WriteLine("Existing elements are never overwritten unless --force is specified.");
        output.WriteLine("Wildcards '*' and '?' are supported in the final component of source paths.");
        output.WriteLine("Wildcards are not allowed in the destination path.");
        output.WriteLine();
        output.WriteLine("Examples:");
        output.WriteLine("  cp local::C:/home/test.txt sharepoint::Documents/test.txt");
        output.WriteLine("  cp test.txt backup/");
        output.WriteLine("  cp -r project ftp::backup/");
        output.WriteLine("  cp -fv a.txt b.txt archive/");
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

        /// <summary>Gets or sets whether to copy directories recursively.</summary>
        public bool Recursive
        {
            get; set;
        }


        /// <summary>Gets or sets whether to overwrite existing destination elements.</summary>
        public bool Force
        {
            get; set;
        }


        /// <summary>Gets or sets whether to display each completed source copy.</summary>
        public bool Verbose
        {
            get; set;
        }


        /// <summary>Gets or sets whether to display the command help.</summary>
        public bool Help
        {
            get; set;
        }


        /// <summary>Gets the list of source and destination paths.</summary>
        public List<string> Paths
        {
            get;
        } = new();
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // [class] _Source                                                                                                  //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Contains a resolved source.</summary>
    private sealed class _Source
    {
        //////////////////////////////////////////////////////////////////////////////////////////////////////////////////
        // constructors                                                                                                 //
        //////////////////////////////////////////////////////////////////////////////////////////////////////////////////

        /// <summary>Creates a new instance of this class.</summary>
        /// <param name="attachment">The attachment associated with the source.</param>
        /// <param name="element">The element associated with the source.</param>
        public _Source(Attachment attachment, IElement element)
        {
            Attachment = attachment;
            Element = element;
        }



        //////////////////////////////////////////////////////////////////////////////////////////////////////////////////
        // public properties                                                                                            //
        //////////////////////////////////////////////////////////////////////////////////////////////////////////////////

        /// <summary>Gets the attachment associated with the source.</summary>
        public Attachment Attachment
        {
            get;
        }


        /// <summary>Gets the element associated with the source.</summary>
        public IElement Element
        {
            get;
        }
    }
}
