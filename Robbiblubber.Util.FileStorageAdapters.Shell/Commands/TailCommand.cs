namespace Robbiblubber.Util.FileStorageAdapters.Shell.Commands;

using System.Globalization;
using System.Text;



/// <summary>Writes the last lines of text files.</summary>
public sealed class TailCommand: IShellCommand
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // private static methods                                                                                           //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Prints the command usage to the specified writer.</summary>
    /// <param name="output">The writer to which the usage information is written.</param>
    private static void _PrintUsage(TextWriter output)
    {
        output.WriteLine("Usage: tail [options] <file...>");
    }


    /// <summary>Parses a non-negative line count.</summary>
    /// <param name="value">The string value to parse.</param>
    /// <returns>Returns the parsed line count.</returns>
    private static int _ParseLineCount(string value)
    {
        if(!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int count)) { throw new ArgumentException($"'{value}' is not a valid non-negative line count."); }

        return count;
    }


    /// <summary>Parses the command arguments.</summary>
    /// <param name="args">The command-line arguments.</param>
    /// <returns>Returns the parsed options.</returns>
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

            if(parseOptions && args[i] is "--lines" or "-n")
            {
                if(++i >= args.Length) { throw new ArgumentException($"Option '{args[i - 1]}' requires a value."); }
                options.Lines = _ParseLineCount(args[i]);
                continue;
            }

            if(parseOptions && args[i].StartsWith("--lines=", StringComparison.Ordinal))
            {
                options.Lines = _ParseLineCount(args[i][8..]);
                continue;
            }

            if(parseOptions && args[i] is "--help" or "-?")
            {
                options.Help = true;
                continue;
            }

            if(parseOptions && args[i].StartsWith("-", StringComparison.Ordinal) && args[i].Length > 1)
            {
                throw new ArgumentException($"Unknown option '{args[i]}'.");
            }

            options.Paths.Add(args[i]);
        }

        return options;
    }


    /// <summary>Resolves file paths and wildcard paths.</summary>
    /// <param name="context">The shell context.</param>
    /// <param name="paths">The file paths to resolve.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>Returns a list of resolved files.</returns>
    private static async Task<IReadOnlyList<(Attachment Attachment, IFile File)>> _ResolveFilesAsync(ShellContext context, IEnumerable<string> paths, CancellationToken cancellationToken)
    {
        List<(Attachment Attachment, IFile File)> files = new();

        foreach(string i in paths)
        {
            IReadOnlyList<(Attachment Attachment, IElement Element)> matches = await context.ResolveElementsAsync(i, cancellationToken).ConfigureAwait(false);

            foreach((Attachment attachment, IElement element) in matches)
            {
                IFile file = element as IFile ?? throw new FileNotFoundException($"'{i}' is not a file.", i);
                files.Add((attachment, file));
            }
        }

        return files;
    }


    /// <summary>Prints a file heading.</summary>
    /// <param name="output">The output writer.</param>
    /// <param name="attachment">The attachment.</param>
    /// <param name="file">The file.</param>
    private static void _PrintHeading(TextWriter output, Attachment attachment, IFile file)
    {
        output.WriteLine($"==> {attachment.Name}::{file.Path} <==");
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // [interface] IShellCommand                                                                                        //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <inheritdoc />
    public string Name
    {
        get { return "tail"; }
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

        IReadOnlyList<(Attachment Attachment, IFile File)> files = await _ResolveFilesAsync(context, options.Paths, cancellationToken).ConfigureAwait(false);
        bool headings = files.Count > 1;

        for(int i = 0; i < files.Count; i++)
        {
            if(headings)
            {
                if(i > 0) { context.Output.WriteLine(); }
                _PrintHeading(context.Output, files[i].Attachment, files[i].File);
            }

            if(options.Lines == 0) { continue; }

            await using Stream stream = await files[i].File.ReadAsync(cancellationToken).ConfigureAwait(false);
            using StreamReader reader = new(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, bufferSize: 81920, leaveOpen: true);
            Queue<string> lines = new();
            string? line;

            while((line = await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false)) is not null)
            {
                if(lines.Count == options.Lines) { lines.Dequeue(); }
                lines.Enqueue(line);
            }

            foreach(string k in lines) { context.Output.WriteLine(k); }
        }

        await context.Output.FlushAsync().ConfigureAwait(false);
    }


    /// <inheritdoc />
    public void PrintHelp(TextWriter? output = null)
    {
        output ??= Console.Out;

        output.WriteLine("Writes the last lines of one or more text files.");
        output.WriteLine();
        _PrintUsage(output);
        output.WriteLine();
        output.WriteLine("Arguments:");
        output.WriteLine("  file                 One or more files or wildcard paths.");
        output.WriteLine();
        output.WriteLine("Options:");
        output.WriteLine("  -n, --lines <count>  Number of lines to write; the default is 10.");
        output.WriteLine("  --                   Ends option processing.");
        output.WriteLine("  -?, --help           Displays this help.");
        output.WriteLine();
        output.WriteLine("Files are read as UTF-8 with automatic byte-order-mark detection.");
        output.WriteLine("Wildcards '*' and '?' are supported in the final path component.");
        output.WriteLine("The complete stream is read, so tail also works with non-seekable adapters.");
        output.WriteLine();
        output.WriteLine("Examples:");
        output.WriteLine("  tail application.log");
        output.WriteLine("  tail -n 20 *.log");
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

        /// <summary>Gets or sets the number of lines to write.</summary>
        public int Lines
        {
            get; set;
        } = 10;


        /// <summary>Gets or sets a value indicating whether help was requested.</summary>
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
