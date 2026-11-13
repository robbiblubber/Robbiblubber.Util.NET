namespace Robbiblubber.Util.FileStorageAdapters.Shell.Commands;

using System.Text;



/// <summary>Writes file contents to the shell output.</summary>
public sealed class CatCommand: IShellCommand
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // private static methods                                                                                           //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Prints the command usage to the specified writer.</summary>
    /// <param name="output">The writer that receives usage information.</param>
    private static void _PrintUsage(TextWriter output)
    {
        output.WriteLine("Usage: cat [options] <file...>");
    }


    /// <summary>Parses the command arguments.</summary>
    /// <param name="args">The command-line arguments.</param>
    /// <returns>The parsed command options.</returns>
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

            if(parseOptions && i is "--number" or "-n")
            {
                options.Number = true;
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
        get { return "cat"; }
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

        List<IFile> files = new();
        foreach(string i in options.Paths)
        {
            IReadOnlyList<(Attachment Attachment, IElement Element)> matches = await context.ResolveElementsAsync(i, cancellationToken).ConfigureAwait(false);

            foreach((Attachment attachment, IElement element) in matches)
            {
                files.Add(element as IFile ?? throw new FileNotFoundException($"'{attachment.Name}::{element.Path}' is not a file.", i));
            }
        }

        long lineNumber = 0;
        char[] buffer = new char[81920];

        foreach(IFile i in files)
        {
            await using Stream stream = await i.ReadAsync(cancellationToken).ConfigureAwait(false);
            using StreamReader reader = new(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, bufferSize: 81920, leaveOpen: true);

            if(options.Number)
            {
                string? line;
                while((line = await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false)) is not null)
                {
                    context.Output.WriteLine($"{++lineNumber,6}\t{line}");
                }
            }
            else
            {
                int count;
                while((count = await reader.ReadAsync(buffer.AsMemory(), cancellationToken).ConfigureAwait(false)) > 0)
                {
                    await context.Output.WriteAsync(buffer.AsMemory(0, count), cancellationToken).ConfigureAwait(false);
                }
            }
        }

        context.Output.WriteLine();
        await context.Output.FlushAsync().ConfigureAwait(false);
    }


    /// <inheritdoc />
    public void PrintHelp(TextWriter? output = null)
    {
        output ??= Console.Out;

        output.WriteLine("Writes the contents of one or more text files to the shell output.");
        output.WriteLine();
        _PrintUsage(output);
        output.WriteLine();
        output.WriteLine("Arguments:");
        output.WriteLine("  file           One or more files to concatenate.");
        output.WriteLine();
        output.WriteLine("Options:");
        output.WriteLine("  -n, --number   Numbers output lines.");
        output.WriteLine("  --              Ends option processing.");
        output.WriteLine("  -?, --help      Displays this help.");
        output.WriteLine();
        output.WriteLine("Files are read as UTF-8 with automatic byte-order-mark detection.");
        output.WriteLine("Wildcards '*' and '?' are supported in the final path component.");
        output.WriteLine();
        output.WriteLine("Examples:");
        output.WriteLine("  cat readme.txt");
        output.WriteLine("  cat -n part1.txt part2.txt");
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

        /// <summary>Gets or sets a value indicating whether to number output lines.</summary>
        public bool Number
        {
            get; set;
        }


        /// <summary>Gets or sets a value indicating whether to display help.</summary>
        public bool Help
        {
            get; set;
        }


        /// <summary>Gets the list of file paths to concatenate.</summary>
        public List<string> Paths
        {
            get;
        } = new();
    }
}
