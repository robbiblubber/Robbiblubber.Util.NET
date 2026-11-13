namespace Robbiblubber.Util.FileStorageAdapters.Shell.Commands;

using System.ComponentModel;
using System.Diagnostics;



/// <summary>Opens a file with the application registered by the operating system.</summary>
public sealed class OpenCommand: IShellCommand
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // private static methods                                                                                           //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Prints the command usage to the specified writer.</summary>
    /// <param name="output">The writer to which the usage information will be written.</param>
    private static void _PrintUsage(TextWriter output)
    {
        output.WriteLine("Usage: open [--] <file>");
    }


    /// <summary>Creates a valid local file name from a storage file name.</summary>
    /// <param name="name">The storage file name.</param>
    /// <returns>Returns a valid local file name.</returns>
    private static string _GetLocalFileName(string name)
    {
        HashSet<char> invalid = Path.GetInvalidFileNameChars().ToHashSet();
        char[] characters = name.Select(i => invalid.Contains(i) || i is '/' or '\\' ? '_' : i).ToArray();
        string localName = new string(characters).TrimEnd(' ', '.');

        if(string.IsNullOrWhiteSpace(localName) || localName is "." or "..") { return "file"; }

        if(OperatingSystem.IsWindows())
        {
            string stem = Path.GetFileNameWithoutExtension(localName);
            string[] reserved = { "CON", "PRN", "AUX", "NUL" };
            bool isReserved = reserved.Contains(stem, StringComparer.OrdinalIgnoreCase) ||
                                               (stem.Length == 4 && (stem.StartsWith("COM", StringComparison.OrdinalIgnoreCase) ||
                                                stem.StartsWith("LPT", StringComparison.OrdinalIgnoreCase)) && stem[3] is >= '1' and <= '9');

            if(isReserved) { localName = "_" + localName; }
        }

        return localName;
    }


    /// <summary>Downloads a storage file to a unique temporary location.</summary>
    /// <param name="file">The storage file to download.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>Returns the local path to the downloaded file.</returns>
    private static async Task<string> _DownloadTemporaryAsync(IFile file,CancellationToken cancellationToken)
    {
        string directory = Path.Combine(Path.GetTempPath(), "rush", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);

        string localPath = Path.Combine(directory, _GetLocalFileName(file.Name));
        await file.DownloadAsync(localPath, overwrite: false, cancellationToken: cancellationToken).ConfigureAwait(false);

        return localPath;
    }


    /// <summary>Opens a local path through the operating system.</summary>
    /// <param name="localPath">The local path to open.</param>
    /// <param name="displayPath">The display path for error messages.</param>
    private static void _OpenLocalPath(string localPath, string displayPath)
    {
        try
        {
            ProcessStartInfo info = new() { FileName = localPath, UseShellExecute = true };
            Process.Start(info);
        }
        catch(Exception ex) when(ex is Win32Exception or InvalidOperationException or PlatformNotSupportedException or FileNotFoundException)
        {
            throw new InvalidOperationException($"Could not open '{displayPath}': {ex.Message}", ex);
        }
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // [interface] IShellCommand                                                                                        //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <inheritdoc />
    public string Name
    {
        get { return "open"; }
    }


    /// <inheritdoc />
    public async Task ExecuteAsync(ShellContext context, string[] args, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(args);
        cancellationToken.ThrowIfCancellationRequested();

        if(args.Length == 1 && args[0] is "-?" or "--help")
        {
            PrintHelp(context.Output);
            return;
        }

        if(args.Length > 0 && args[0] != "--" && args[0].StartsWith("-", StringComparison.Ordinal))
        {
            throw new ArgumentException($"Unknown option '{args[0]}'.");
        }

        string? path = args.Length switch
        {
            1 => args[0],
            2 when args[0] == "--" => args[1],
            _ => null
        };

        if(path is null)
        {
            _PrintUsage(context.Output);
            return;
        }

        IReadOnlyList<(Attachment Attachment, IElement Element)> matches = await context.ResolveElementsAsync(path, cancellationToken).ConfigureAwait(false);

        if(matches.Count != 1) { throw new InvalidOperationException($"Path '{path}' matches {matches.Count} elements; exactly one file is required."); }

        Attachment attachment = matches[0].Attachment;
        IFile file = matches[0].Element as IFile ?? throw new FileNotFoundException($"'{attachment.Name}::{matches[0].Element.Path}' is not a file.", path);
        string displayPath = $"{attachment.Name}::{file.Path}";
        string localPath;

        if(attachment.Adapter is ILocalFilePathProvider provider && provider.TryGetLocalPath(file, out string providedPath))
        {
            if(string.IsNullOrWhiteSpace(providedPath)) { throw new InvalidOperationException( $"Adapter '{attachment.AdapterKey}' returned an empty local path for '{displayPath}'."); }

            localPath = Path.GetFullPath(providedPath);
            if(!File.Exists(localPath)) { throw new FileNotFoundException($"The local file '{localPath}' returned for '{displayPath}' was not found.", localPath); }
        }
        else { localPath = await _DownloadTemporaryAsync(file, cancellationToken).ConfigureAwait(false); }

        cancellationToken.ThrowIfCancellationRequested();
        _OpenLocalPath(localPath, displayPath);
    }


    /// <inheritdoc />
    public void PrintHelp(TextWriter? output = null)
    {
        output ??= Console.Out;

        output.WriteLine("Opens a file with the application registered by the operating system.");
        output.WriteLine();
        _PrintUsage(output);
        output.WriteLine();
        output.WriteLine("Arguments:");
        output.WriteLine("  file           File in the current or a named attachment.");
        output.WriteLine();
        output.WriteLine("Options:");
        output.WriteLine("  --             Ends option processing for paths beginning with '-'.");
        output.WriteLine("  -?, --help     Displays this help.");
        output.WriteLine();
        output.WriteLine("Wildcards '*' and '?' are allowed but must match exactly one file.");
        output.WriteLine("Files with a directly accessible local path are opened in place.");
        output.WriteLine("Other files are downloaded to a unique location below the system temporary");
        output.WriteLine("directory. Changes to this temporary copy are not uploaded to the adapter.");
        output.WriteLine("A desktop environment and a registered application are required.");
        output.WriteLine();
        output.WriteLine("Examples:");
        output.WriteLine("  open report.pdf");
        output.WriteLine("  open sharepoint::Documents/report.pdf");
        output.WriteLine("  open -- -report.pdf");
    }
}
