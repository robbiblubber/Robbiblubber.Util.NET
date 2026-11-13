namespace Robbiblubber.Util.FileStorageAdapters.Shell.Commands;



/// <summary>Moves files and directories.</summary>
public sealed class MvCommand: IShellCommand
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // private static methods                                                                                           //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Prints the command usage to the specified writer.</summary>
    /// <param name="output">The writer to which the usage information will be written.</param>
    private static void _PrintUsage(TextWriter output)
    {
        output.WriteLine("Usage: mv [options] <source...> <destination>");
    }


    /// <summary>Parses the command arguments.</summary>
    /// <param name="args">The command-line arguments to parse.</param>
    /// <returns>Returns the parsed command options.</returns>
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


    /// <summary>Checks whether a path ends with a directory separator.</summary>
    /// <param name="path">The path to check.</param>
    /// <returns>Returns <c>true</c> if the path ends with a directory separator; otherwise, <c>false</c>.</returns>
    private static bool _EndsWithDirectorySeparator(string path)
    {
        return path.EndsWith("/", StringComparison.Ordinal) || path.EndsWith("\\", StringComparison.Ordinal);
    }


    /// <summary>Checks whether two elements identify the same attachment element.</summary>
    /// <param name="sourceAttachment">The source attachment.</param>
    /// <param name="source">The source element.</param>
    /// <param name="destinationAttachment">The destination attachment.</param>
    /// <param name="destination">The destination element.</param>
    /// <returns>Returns <c>true</c> if the elements identify the same attachment element; otherwise, <c>false</c>.</returns>
    private static bool _IsSameElement(Attachment sourceAttachment, IElement source, Attachment destinationAttachment, IElement destination)
    {
        if(!ReferenceEquals(sourceAttachment, destinationAttachment)) { return false; }
        if(ReferenceEquals(source, destination)) { return true; }

        return string.Equals(source.Path, destination.Path, StringComparison.Ordinal);
    }


    /// <summary>Moves a source into a destination directory.</summary>
    /// <param name="context">The shell context.</param>
    /// <param name="source">The source to move.</param>
    /// <param name="destinationAttachment">The destination attachment.</param>
    /// <param name="destinationDirectory">The destination directory.</param>
    /// <param name="destinationName">The name of the destination element.</param>
    /// <param name="options">The command options.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>Returns the moved element.</returns>
    private static async Task<IElement> _MoveAsync(ShellContext context, _Source source, Attachment destinationAttachment, IDirectory destinationDirectory, string destinationName, _Options options, CancellationToken cancellationToken)
    {
        IElement? existing = await destinationDirectory.TryGetElementAsync(destinationName, cancellationToken).ConfigureAwait(false);

        if(existing is not null && _IsSameElement(source.Attachment, source.Element, destinationAttachment, existing)) { throw new InvalidOperationException("Source and destination are the same element."); }

        string sourcePath = $"{source.Attachment.Name}::{source.Element.Path}";
        IElement result = await source.Element.MoveToAsync(destinationDirectory, destinationName, options.Force, cancellationToken).ConfigureAwait(false);

        if(options.Verbose)
        {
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
        get { return "mv"; }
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
        if(ShellContext.ContainsWildcards(destinationPath)) { throw new ArgumentException("Wildcards are not allowed in the destination path.", nameof(args)); }

        List<_Source> sources = new();

        foreach(string i in options.Paths.Take(options.Paths.Count - 1))
        {
            IReadOnlyList<(Attachment Attachment, IElement Element)> matches = await context.ResolveElementsAsync(i, cancellationToken).ConfigureAwait(false);

            foreach((Attachment attachment, IElement element) in matches)
            {
                if(context._IsAttachmentEntry(attachment, element)) { throw new InvalidOperationException($"Cannot move attachment entry '{attachment.Name}'."); }
                if(context._IsCurrentDirectoryOrAncestor(attachment, element)) { throw new InvalidOperationException("Cannot move the current directory or one of its ancestors."); }

                sources.Add(new _Source(attachment, element));
            }
        }

        (Attachment Attachment, IElement Element)? destination = await context.TryResolveElementAsync(destinationPath, cancellationToken).ConfigureAwait(false);

        if(sources.Count > 1)
        {
            if(destination?.Element is not IDirectory destinationDirectory) { throw new DirectoryNotFoundException( "The destination must be an existing directory when moving multiple sources."); }

            foreach(_Source i in sources)
            {
                await _MoveAsync(context, i, destination.Value.Attachment, destinationDirectory, i.Element.Name, options, cancellationToken).ConfigureAwait(false);
            }

            return;
        }

        _Source source = sources[0];
        if(destination?.Element is IDirectory existingDirectory)
        {
            await _MoveAsync(context, source, destination.Value.Attachment, existingDirectory, source.Element.Name, options, cancellationToken).ConfigureAwait(false);

            return;
        }

        if(destination.HasValue)
        {
            IDirectory destinationParent = destination.Value.Element.Parent ?? throw new InvalidOperationException("The destination element does not have a parent directory.");

            await _MoveAsync(context, source, destination.Value.Attachment, destinationParent, destination.Value.Element.Name, options, cancellationToken).ConfigureAwait(false);
            return;
        }

        if(_EndsWithDirectorySeparator(destinationPath)) { throw new DirectoryNotFoundException($"Destination directory '{destinationPath}' was not found."); }

        (Attachment parentAttachment, IDirectory parentDirectory, string destinationName) = await context.ResolveParentAsync(destinationPath, cancellationToken).ConfigureAwait(false);

        await _MoveAsync(context, source, parentAttachment, parentDirectory, destinationName, options, cancellationToken).ConfigureAwait(false);
    }


    /// <inheritdoc />
    public void PrintHelp(TextWriter? output = null)
    {
        output ??= Console.Out;

        output.WriteLine("Moves or renames files and directories, including between attachments.");
        output.WriteLine();
        _PrintUsage(output);
        output.WriteLine();
        output.WriteLine("Arguments:");
        output.WriteLine("  source         One or more existing files or directories.");
        output.WriteLine("  destination    Existing directory or destination path and name.");
        output.WriteLine();
        output.WriteLine("Options:");
        output.WriteLine("  -f, --force    Overwrites existing destination elements.");
        output.WriteLine("  -v, --verbose  Displays each completed move.");
        output.WriteLine("  --              Ends option processing.");
        output.WriteLine("  -?, --help      Displays this help.");
        output.WriteLine();
        output.WriteLine("Multiple sources require an existing destination directory. Moving the");
        output.WriteLine("current directory, one of its ancestors, or an attachment entry is refused.");
        output.WriteLine("Wildcards '*' and '?' are supported in the final component of source paths.");
        output.WriteLine("Wildcards are not allowed in the destination path.");
        output.WriteLine();
        output.WriteLine("Examples:");
        output.WriteLine("  mv old.txt new.txt");
        output.WriteLine("  mv a.txt b.txt archive/");
        output.WriteLine("  mv -fv local::temp.txt sharepoint::Documents/");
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

        /// <summary>Gets or sets whether to overwrite existing destination elements.</summary>
        public bool Force
        {
            get; set;
        }


        /// <summary>Gets or sets whether to display each completed move.</summary>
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

    /// <summary>This class contains a resolved source.</summary>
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
