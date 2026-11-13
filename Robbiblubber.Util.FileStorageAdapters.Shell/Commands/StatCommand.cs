namespace Robbiblubber.Util.FileStorageAdapters.Shell.Commands;

using System.Globalization;



/// <summary>Displays storage element metadata.</summary>
public sealed class StatCommand: IShellCommand
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // private static methods                                                                                           //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Prints the command usage to the specified writer.</summary>
    /// <param name="output">The writer to which the usage information is written.</param>
    private static void _PrintUsage(TextWriter output)
    {
        output.WriteLine("Usage: stat [options] <path...>");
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


    /// <summary>Formats an optional date and time value.</summary>
    /// <param name="value">The date and time value to format.</param>
    /// <returns>Returns the formatted date and time string, or "-" if the value is null.</returns>
    private static string _FormatDate(DateTimeOffset? value)
    {
        return value?.ToString("yyyy-MM-dd HH:mm:ss zzz", CultureInfo.InvariantCulture) ?? "-";
    }


    /// <summary>Formats an optional string value.</summary>
    /// <param name="value">The string value to format.</param>
    /// <returns>Returns the formatted string, or "-" if the value is null or empty.</returns>
    private static string _FormatValue(string? value)
    {
        return string.IsNullOrEmpty(value) ? "-" : value;
    }


    /// <summary>Prints the metadata of an element.</summary>
    /// <param name="output">The writer to which the metadata is written.</param>
    /// <param name="attachment">The attachment containing the element.</param>
    /// <param name="element">The element whose metadata is printed.</param>
    private static void _PrintElement(TextWriter output, Attachment attachment, IElement element)
    {
        string type = element is IDirectory ? "directory" : element is IFile ? "file" : "element";

        output.WriteLine($"Attachment:  {attachment.Name}");
        output.WriteLine($"Type:        {type}");
        output.WriteLine($"Name:        {element.Name}");
        output.WriteLine($"Path:        {element.Path}");
        output.WriteLine($"Size:        {element.Size.ToString(CultureInfo.InvariantCulture)} bytes");
        output.WriteLine($"Created:     {_FormatDate(element.CreatedAt)}");
        output.WriteLine($"Modified:    {_FormatDate(element.ModifiedAt)}");
        output.WriteLine($"Content-Type: {_FormatValue(element.ContentType)}");
        output.WriteLine($"ETag:        {_FormatValue(element.ETag)}");
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // [interface] IShellCommand                                                                                        //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <inheritdoc />
    public string Name
    {
        get { return "stat"; }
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

        bool first = true;
        foreach(string i in options.Paths)
        {
            IReadOnlyList<(Attachment Attachment, IElement Element)> matches = await context.ResolveElementsAsync(i, cancellationToken).ConfigureAwait(false);

            foreach((Attachment attachment, IElement element) in matches)
            {
                if(!first) { context.Output.WriteLine(); }
                _PrintElement(context.Output, attachment, element);
                first = false;
            }
        }

        await context.Output.FlushAsync().ConfigureAwait(false);
    }


    /// <inheritdoc />
    public void PrintHelp(TextWriter? output = null)
    {
        output ??= Console.Out;

        output.WriteLine("Displays metadata for files and directories.");
        output.WriteLine();
        _PrintUsage(output);
        output.WriteLine();
        output.WriteLine("Arguments:");
        output.WriteLine("  path           One or more files, directories, or wildcard paths.");
        output.WriteLine();
        output.WriteLine("Options:");
        output.WriteLine("  --             Ends option processing.");
        output.WriteLine("  -?, --help     Displays this help.");
        output.WriteLine();
        output.WriteLine("Wildcards '*' and '?' are supported in the final path component.");
        output.WriteLine("Unavailable metadata is displayed as '-'.");
        output.WriteLine();
        output.WriteLine("Examples:");
        output.WriteLine("  stat report.pdf");
        output.WriteLine("  stat *.txt");
        output.WriteLine("  stat sharepoint::Documents/report.pdf");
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

        /// <summary>Gets or sets a value indicating whether help was requested.</summary>
        public bool Help
        {
            get; set;
        }


        /// <summary>Gets the list of paths to display metadata for.</summary>
        public List<string> Paths
        {
            get;
        } = new();
    }
}
