namespace Robbiblubber.Util.FileStorageAdapters.Shell.Commands;

using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

using Robbiblubber.Spellbook;



/// <summary>Attaches file systems and lists existing attachments.</summary>
public sealed class AttachCommand: IShellCommand
{



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // private static methods                                                                                           //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Prints the command usage to the specified writer.</summary>
    /// <param name="output">The output writer.</param>
    private static void _PrintUsage(TextWriter output)
    {
        output.WriteLine("Usage: attach <adapter> [arguments...] [as <name>]");
        output.WriteLine("       attach --file|-f [--password <password>] <path> [as <name>]");
        output.WriteLine("       attach --save|-s [--password <password>] <path>");
        output.WriteLine("       attach --list|-l");
    }


    /// <summary>Parses options for saving or loading an attachment configuration.</summary>
    /// <param name="args">The command arguments.</param>
    /// <param name="allowName">Whether to allow specifying a name.</param>
    /// <returns>The parsed configuration file options.</returns>
    private static _ConfigFileOptions _ParseConfigFileOptions(string[] args, bool allowName)
    {
        int end = args.Length;
        string? name = null;

        if(allowName && args.Length >= 4 && string.Equals(args[^2], "as", StringComparison.OrdinalIgnoreCase))
        {
            name = args[^1];
            if(string.IsNullOrWhiteSpace(name)) { throw new ArgumentException("The attachment name must not be empty."); }

            end -= 2;
        }

        string? path = null;
        string? password = null;
        bool passwordSpecified = false;

        for(int i = 1; i < end; i++)
        {
            if(args[i] == "--password")
            {
                if(passwordSpecified) { throw new ArgumentException("Option '--password' was specified more than once."); }
                if(++i >= end) { throw new ArgumentException("Option '--password' requires a value."); }

                password = args[i];
                if(string.IsNullOrEmpty(password)) { throw new ArgumentException("The configuration password must not be empty."); }
                passwordSpecified = true;
                continue;
            }

            if(args[i].StartsWith("-", StringComparison.Ordinal))
            {
                throw new ArgumentException($"Unknown configuration option '{args[i]}'.");
            }

            if(path is not null) { throw new ArgumentException("Only one configuration path can be specified."); }
            path = args[i];
        }

        if(string.IsNullOrWhiteSpace(path))
        {
            throw new ArgumentException(allowName ? "Usage: attach --file|-f [--password <password>] <path> [as <name>]" : "Usage: attach --save|-s [--password <password>] <path>");
        }

        return new _ConfigFileOptions { Path = path, Password = password, PasswordSpecified = passwordSpecified, Name = name };
    }


    /// <summary>Encrypts a serialized attachment configuration.</summary>
    /// <param name="config">The serialized configuration.</param>
    /// <param name="password">The password to use for encryption.</param>
    /// <returns>The encrypted configuration.</returns>
    private static string _EncryptConfig(string config, string password)
    {
        FunnelCake funnelCake = new FunnelCake(Base62.DEFAULT, password);
        return funnelCake.EncodeString(config);
    }


    /// <summary>Decrypts a serialized attachment configuration.</summary>
    /// <param name="config">The serialized configuration.</param>
    /// <param name="password">The password to use for decryption.</param>
    /// <returns>The decrypted configuration.</returns>
    private static string _DecryptConfig(string config, string password)
    {
        try
        {
            FunnelCake funnelCake = new FunnelCake(Base62.DEFAULT, password);
            return funnelCake.DecodeToString(config.Trim());
        }
        catch(Exception ex) { throw new InvalidDataException("The attachment configuration could not be decrypted.", ex); }
    }


    /// <summary>Tries to parse a serialized attachment configuration.</summary>
    /// <param name="value">The serialized configuration.</param>
    /// <param name="data">The parsed configuration data.</param>
    /// <returns>True if the configuration was successfully parsed; otherwise, false.</returns>
    private static bool _TryParseConfig(string value, out JsonObject? data)
    {
        try
        {
            data = JsonNode.Parse(value) as JsonObject;
            return data is not null;
        }
        catch(JsonException) { data = null; return false; }
    }


    /// <summary>Reads a non-empty configuration password.</summary>
    /// <param name="context">The shell context.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>The configuration password.</returns>
    private static async Task<string> _ReadConfigPasswordAsync(ShellContext context, CancellationToken cancellationToken)
    {
        while(true)
        {
            string? password = await context.ReadPasswordAsync("Configuration password: ", cancellationToken).ConfigureAwait(false);
            if(password is null) { throw new EndOfStreamException("Input ended while reading the configuration password."); }
            if(password.Length > 0) { return password; }

            context.Error.WriteLine("The configuration password must not be empty.");
        }
    }


    /// <summary>Saves the current attachment configuration.</summary>
    /// <param name="context">The shell context.</param>
    /// <param name="args">The command-line arguments.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    private static async Task _SaveConfigAsync(ShellContext context, string[] args, CancellationToken cancellationToken)
    {
        _ConfigFileOptions options = _ParseConfigFileOptions(args, allowName: false);

        Attachment attachment = context.CurrentAttachment ?? throw new InvalidOperationException("No file system is attached.");
        IDirectory directory = context.CurrentDirectory ?? throw new InvalidOperationException("No current directory is available.");
        IConfigurableAttacher attacher = attachment.Attacher as IConfigurableAttacher ?? throw new NotSupportedException($"Adapter '{attachment.AdapterKey}' does not support saved configurations.");

        AttachConfig config = attacher.CreateConfig(attachment.Adapter, directory);
        string contentText = config.Serialize().ToJsonString(new JsonSerializerOptions { WriteIndented = true }) + Environment.NewLine;
        if(options.PasswordSpecified) { contentText = _EncryptConfig(contentText, options.Password!); }

        using MemoryStream content = new(Encoding.UTF8.GetBytes(contentText), writable: false);

        (Attachment destinationAttachment, IDirectory parent, string name) = await context.ResolveParentAsync(options.Path, cancellationToken).ConfigureAwait(false);
        IFile file = await parent.CreateFileAsync(name, content, overwrite: true, cancellationToken: cancellationToken).ConfigureAwait(false);

        string protection = options.PasswordSpecified ? "encrypted " : string.Empty;
        context.Output.WriteLine($"Saved {protection}attachment configuration to '{destinationAttachment.Name}::{file.Path}'.");
    }


    /// <summary>Loads and attaches a persisted attachment configuration.</summary>
    /// <param name="context">The shell context.</param>
    /// <param name="args">The command-line arguments.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>Returns a task that represents the asynchronous operation.</returns>
    private static async Task _AttachFileAsync(ShellContext context, string[] args, CancellationToken cancellationToken)
    {
        _ConfigFileOptions options = _ParseConfigFileOptions(args, allowName: true);

        (Attachment _, IElement element) = await context.ResolveElementAsync(options.Path, cancellationToken).ConfigureAwait(false);
        IFile file = element as IFile ?? throw new InvalidOperationException($"'{options.Path}' is not a file.");

        string json;
        await using(Stream stream = await file.ReadAsync(cancellationToken).ConfigureAwait(false))
        using(StreamReader reader = new(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true))
        {
            json = await reader.ReadToEndAsync(cancellationToken).ConfigureAwait(false);
        }

        JsonObject? data;
        if(options.PasswordSpecified)
        {
            string decoded = _DecryptConfig(json, options.Password!);
            if(!_TryParseConfig(decoded, out data)) { throw new FormatException("The decrypted attachment configuration is not a valid JSON object. The password may be incorrect."); }
        }
        else if(!_TryParseConfig(json, out data))
        {
            string password = await _ReadConfigPasswordAsync(context, cancellationToken).ConfigureAwait(false);
            string decoded = _DecryptConfig(json, password);

            if(!_TryParseConfig(decoded, out data)) { throw new FormatException("The decrypted attachment configuration is not a valid JSON object. The password may be incorrect."); }
        }

        AttachConfig config = AttachConfig.Open(data!);
        IAttacher attacher = context.GetAttacher(config.AdapterKey) ?? throw new InvalidOperationException($"Adapter '{config.AdapterKey}' is not available.");

        Attachment attachment = context.Attach(attacher, options.Name, config);
        context.Output.WriteLine($"Attached {attachment.AdapterKey} as {attachment.Name}.");
    }


    /// <summary>Prints the existing attachments.</summary>
    /// <param name="context">The shell context.</param>
    private static void _PrintAttachments(ShellContext context)
    {
        Attachment[] attachments = context.Attachments.OrderBy(i => i.Name, StringComparer.OrdinalIgnoreCase).ToArray();

        if(attachments.Length == 0)
        {
            context.Output.WriteLine("No file systems are attached.");
            return;
        }

        int nameWidth = Math.Max("NAME".Length, attachments.Max(i => i.Name.Length));
        int adapterWidth = Math.Max("ADAPTER".Length, attachments.Max(i => i.AdapterKey.Length));

        string nameHeader = "NAME".PadRight(nameWidth);
        string adapterHeader = "ADAPTER".PadRight(adapterWidth);
        context.Output.WriteLine($"  {nameHeader}  {adapterHeader}  ENTRY");

        foreach(Attachment i in attachments)
        {
            string current = ReferenceEquals(i, context.CurrentAttachment) ? "*" : " ";
            context.Output.WriteLine($"{current} {i.Name.PadRight(nameWidth)}  {i.AdapterKey.PadRight(adapterWidth)}  {i.EntryDirectory.Path}");
        }
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // [interface] IShellCommand                                                                                        //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <inheritdoc />
    public string Name
    {
        get { return "attach"; }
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

        if(args.Length == 1 && args[0] is "-l" or "--list")
        {
            _PrintAttachments(context);
            return;
        }

        if(args.Length > 0 && args[0] is "-s" or "--save")
        {
            await _SaveConfigAsync(context, args, cancellationToken).ConfigureAwait(false);
            return;
        }

        if(args.Length > 0 && args[0] is "-f" or "--file")
        {
            await _AttachFileAsync(context, args, cancellationToken).ConfigureAwait(false);
            return;
        }

        if(args.Length == 0)
        {
            _PrintUsage(context.Output);
            return;
        }

        if(args[0].StartsWith("-", StringComparison.Ordinal)) { throw new ArgumentException($"Unknown option '{args[0]}'."); }

        IAttacher attacher = context.GetAttacher(args[0]) ?? throw new ArgumentException($"Unknown adapter '{args[0]}'.", nameof(args));

        if(args.Length == 2 && args[1] is "-?" or "--help")
        {
            attacher.PrintHelp(context.Output);
            return;
        }

        int asIndex = args.Length >= 3 && string.Equals(args[^2], "as", StringComparison.OrdinalIgnoreCase) ? args.Length - 2 : -1;
        string? name = null;
        string[] arguments;

        if(asIndex >= 0)
        {
            if(string.IsNullOrWhiteSpace(args[^1])) { throw new ArgumentException("The attachment name must follow 'as' at the end of the command."); }

            name = args[^1];
            arguments = args[1..asIndex];
        }
        else
        {
            arguments = args[1..];
        }

        Attachment attachment = await context.AttachAsync(attacher.Key, name, arguments, cancellationToken).ConfigureAwait(false);

        context.Output.WriteLine($"Attached {attachment.AdapterKey} as {attachment.Name}.");
    }


    /// <inheritdoc />
    public void PrintHelp(TextWriter? output = null)
    {
        output ??= Console.Out;

        output.WriteLine("Attaches a file system or lists the existing attachments.");
        output.WriteLine();
        _PrintUsage(output);
        output.WriteLine();
        output.WriteLine("Arguments:");
        output.WriteLine("  adapter          Adapter key, for example 'lfs' or 'ftp'.");
        output.WriteLine("  arguments        Arguments interpreted by the selected adapter.");
        output.WriteLine("  name             Optional name used to address the attachment as name::path.");
        output.WriteLine();
        output.WriteLine("Options:");
        output.WriteLine("  -l, --list       Lists all attached file systems.");
        output.WriteLine("  -s, --save PATH  Saves the current attachment configuration.");
        output.WriteLine("  -f, --file PATH  Attaches a configuration read from PATH.");
        output.WriteLine("      --password PW Encrypts or decrypts the configuration with PW.");
        output.WriteLine("  -?, --help       Displays this help.");
        output.WriteLine();
        output.WriteLine("Use 'attach <adapter> --help' for the adapter-specific arguments.");
        output.WriteLine("If no name is specified, the adapter key is used. Further attachments of");
        output.WriteLine("the same type receive a numeric suffix, for example ftp2 and ftp3.");
        output.WriteLine("Relative configuration paths are resolved from the current directory.");
        output.WriteLine("Without --password, saved configurations can contain credentials in plain text.");
        output.WriteLine("When loading without --password, non-JSON content causes a hidden password prompt.");
        output.WriteLine();
        output.WriteLine("Examples:");
        output.WriteLine("  attach lfs C:\\ as local");
        output.WriteLine("  attach ftp ftp.example.org --login as files");
        output.WriteLine("  attach --save local::C:/configs/files.json");
        output.WriteLine("  attach --save --password secret local::C:/configs/files.sec");
        output.WriteLine("  attach --file configs/files.json as files");
        output.WriteLine("  attach --file configs/files.sec --password secret as files");
        output.WriteLine("  attach --list");
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // [class] _ConfigFileOptions                                                                                       //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Contains parsed options for saving or loading an attachment configuration.</summary>
    private sealed class _ConfigFileOptions
    {
        //////////////////////////////////////////////////////////////////////////////////////////////////////////////////
        // public properties                                                                                            //
        //////////////////////////////////////////////////////////////////////////////////////////////////////////////////

        /// <summary>Gets or initializes the configuration file path.</summary>
        public required string Path
        {
            get; init;
        }


        /// <summary>Gets or initializes the password used to encrypt or decrypt the configuration.</summary>
        public string? Password
        {
            get; init;
        }


        /// <summary>Gets or initializes a value indicating whether the password was specified.</summary>
        public bool PasswordSpecified
        {
            get; init;
        }


        /// <summary>Gets or initializes the optional attachment name.</summary>
        public string? Name
        {
            get; init;
        }
    }
}
