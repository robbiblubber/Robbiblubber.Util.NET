namespace Robbiblubber.Util.FileStorageAdapters.Shell.Commands;



/// <summary>Deletes files and directories.</summary>
public sealed class RmCommand: IShellCommand
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // private static methods                                                                                           //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Prints the command usage to the specified writer.</summary>
    /// <param name="output">The writer to which the usage information is written.</param>
    private static void _PrintUsage(TextWriter output)
    {
        output.WriteLine("Usage: rm [options] <target...>");
    }


    /// <summary>Parses the command arguments.</summary>
    /// <param name="args">The command-line arguments to parse.</param>
    /// <returns>Returns An <see cref="_Options"/> instance containing the parsed options.</returns>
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



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // [interface] IShellCommand                                                                                        //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <inheritdoc />
    public string Name
    {
        get { return "rm"; }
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
            IReadOnlyList<(Attachment Attachment, IElement Element)> resolved = await context.TryResolveElementsAsync(i, cancellationToken).ConfigureAwait(false);

            if(resolved.Count == 0)
            {
                if(options.Force) { continue; }
                throw new FileNotFoundException(ShellContext.ContainsWildcards(i) ? $"No elements match '{i}'." : $"Element '{i}' was not found.", i);
            }

            foreach((Attachment attachment, IElement element) in resolved)
            {
                if(element is IDirectory && !options.Recursive)
                {
                    throw new InvalidOperationException($"'{attachment.Name}::{element.Path}' is a directory. " + "Use --recursive to delete directories.");
                }

                if(context._IsAttachmentEntry(attachment, element)) { throw new InvalidOperationException($"Cannot delete attachment entry '{attachment.Name}'."); }
                if(context._IsCurrentDirectoryOrAncestor(attachment, element)) { throw new InvalidOperationException("Cannot delete the current directory or one of its ancestors."); }

                string path = $"{attachment.Name}::{element.Path}";
                await element.DeleteAsync(cancellationToken).ConfigureAwait(false);

                if(options.Verbose) { context.Output.WriteLine($"Deleted '{path}'."); }
            }
        }
    }


    /// <inheritdoc />
    public void PrintHelp(TextWriter? output = null)
    {
        output ??= Console.Out;

        output.WriteLine("Deletes files and directories.");
        output.WriteLine();
        _PrintUsage(output);
        output.WriteLine();
        output.WriteLine("Arguments:");
        output.WriteLine("  target         One or more files or directories to delete.");
        output.WriteLine();
        output.WriteLine("Options:");
        output.WriteLine("  -r, --recursive  Deletes directories and their contents.");
        output.WriteLine("  -f, --force      Ignores targets that do not exist.");
        output.WriteLine("  -v, --verbose    Displays each deleted target.");
        output.WriteLine("  --                Ends option processing.");
        output.WriteLine("  -?, --help        Displays this help.");
        output.WriteLine();
        output.WriteLine("Attachment entries, the current directory, and its ancestors are protected.");
        output.WriteLine("Wildcards '*' and '?' are supported in the final path component.");
        output.WriteLine();
        output.WriteLine("Examples:");
        output.WriteLine("  rm old.txt");
        output.WriteLine("  rm -rv archive");
        output.WriteLine("  rm -f missing.txt");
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

        /// <summary>Gets or sets a value indicating whether to delete directories and their contents.</summary>
        public bool Recursive
        {
            get; set;
        }


        /// <summary>Gets or sets a value indicating whether to ignore targets that do not exist.</summary>
        public bool Force
        {
            get; set;
        }


        /// <summary>Gets or sets a value indicating whether to display each deleted target.</summary>
        public bool Verbose
        {
            get; set;
        }


        /// <summary>Gets or sets a value indicating whether to display the command help.</summary>
        public bool Help
        {
            get; set;
        }


        /// <summary>Gets the list of paths to delete.</summary>
        public List<string> Paths
        {
            get;
        } = new();
    }
}
