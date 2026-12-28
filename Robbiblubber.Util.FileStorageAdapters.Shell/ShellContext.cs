namespace Robbiblubber.Util.FileStorageAdapters.Shell;

using System.Globalization;
using System.Text;

using System.Runtime.Loader;

using Robbiblubber.Spellbook;



/// <summary>Contains the state, services, attachments, and interaction channels of a shell session.</summary>
public sealed class ShellContext: IAttachInteraction, IDisposable
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // public constants                                                                                                 //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>The prompt token for the current attachment name.</summary>
    public const string ATTACHMENT_PROMPT_TOKEN = "<$a>";

    /// <summary>The prompt token for the current directory path.</summary>
    public const string CURRENT_DIRECTORY_PROMPT_TOKEN = "<$cur>";

    /// <summary>The prompt token for the current command number.</summary>
    public const string COMMAND_NUMBER_PROMPT_TOKEN = "<$n>";

    /// <summary>The default prompt template.</summary>
    public const string DEFAULT_PROMPT_TEMPLATE = "<$a>::<$cur>> ";



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // private members                                                                                                  //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>A list of available attachers.</summary>
    private readonly IReadOnlyList<IAttacher> _Attachers;


    /// <summary>A lookup of the available attachers.</summary>
    private readonly IReadOnlyDictionary<string, IAttacher> _AttacherLookup;


    /// <summary>A list of available shell commands.</summary>
    private readonly IReadOnlyList<IShellCommand> _Commands;


    /// <summary>A lookup of the available shell commands.</summary>
    private readonly IReadOnlyDictionary<string, IShellCommand> _CommandLookup;


    /// <summary>A lookup of the attached file systems.</summary>
    private readonly Dictionary<string, Attachment> _Attachments = new(StringComparer.OrdinalIgnoreCase);


    /// <summary>The current attachment.</summary>
    private Attachment? _CurrentAttachment;


    /// <summary>The current directory.</summary>
    private IDirectory? _CurrentDirectory;


    /// <summary>The file used to persist the prompt template.</summary>
    private readonly string _PromptFilePath;


    /// <summary>The current prompt template.</summary>
    private string _PromptTemplate = DEFAULT_PROMPT_TEMPLATE;


    /// <summary>The command history of the current interactive session.</summary>
    private readonly List<string> _History = new();


    /// <summary>Whether this context has been disposed.</summary>
    private bool _Disposed;



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // constructors                                                                                                     //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Creates a new instance of this class.</summary>
    /// <param name="output">The writer used for normal shell output.</param>
    /// <param name="error">The writer used for shell errors.</param>
    /// <param name="promptFilePath">An optional file used to persist the prompt template.</param>
    /// <param name="input">The reader used for interactive shell input.</param>
    public ShellContext(TextWriter? output = null, TextWriter? error = null, string? promptFilePath = null, TextReader? input = null)
    {
        Input = input ?? Console.In;
        Output = output ?? Console.Out;
        Error = error ?? Console.Error;

        _Attachers = _Load<IAttacher>(Error);
        _Commands = _Load<IShellCommand>(Error);

        _AttacherLookup = _Attachers.ToDictionary(i => i.Key, StringComparer.OrdinalIgnoreCase);
        _CommandLookup = _Commands.ToDictionary(i => i.Name, StringComparer.OrdinalIgnoreCase);

        _PromptFilePath = string.IsNullOrWhiteSpace(promptFilePath) ? _GetDefaultPromptFilePath() : Path.GetFullPath(promptFilePath);
        _PromptTemplate = _LoadPrompt(_PromptFilePath);
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // private static methods                                                                                           //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Loads the available attachers.</summary>
    /// <returns>Returns a list of available attachers.</returns>
    /// <param name="error">The writer that receives loading errors.</param>
    /// <typeparam name="T">The extension interface implemented by the types to load.</typeparam>
    private static IReadOnlyList<T> _Load<T>(TextWriter error) where T: class
    {
        ArgumentNullException.ThrowIfNull(error);


        foreach(string i in Directory.GetFiles(PathOp.ApplicationDirectory, "*.dll"))
        {
            try
            {
                AssemblyLoadContext.Default.LoadFromAssemblyPath(i);
            }
            catch(Exception ex) when(ex is BadImageFormatException or FileLoadException) {}
        }

        List<T> rval = new();
        foreach(Type i in ClassOp.GetImplementations<T>())
        {
            try
            {
                rval.Add((T) Activator.CreateInstance(i)!);
            }
            catch(Exception ex) { error.WriteLine($"{i.FullName}: {(ex.InnerException ?? ex).Message}"); }
        }

        return rval.OrderBy(i => i.GetType().FullName, StringComparer.Ordinal).ToArray();
    }


    /// <summary>Disposes the adapter owned by an attachment if it supports disposal.</summary>
    /// <param name="attachment">The attachment whose adapter is disposed.</param>
    private static void _DisposeAttachment(Attachment attachment)
    {
        if(attachment.Adapter is IDisposable disposable) { disposable.Dispose(); }
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // private methods                                                                                                  //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Throws if this context has already been disposed.</summary>
    private void _ThrowIfDisposed()
    {
        if(_Disposed) { throw new ObjectDisposedException(nameof(ShellContext)); }
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // private static methods                                                                                           //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Gets the default path used to persist the prompt template.</summary>
    /// <returns>The path of the persisted prompt-template file.</returns>
    private static string _GetDefaultPromptFilePath()
    {
        string applicationData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);

        if(string.IsNullOrWhiteSpace(applicationData))
        {
            applicationData = AppContext.BaseDirectory;
        }

        return Path.Combine(applicationData, "Robbiblubber", "Rush", "prompt.txt");
    }


    /// <summary>Loads the persisted prompt template.</summary>
    /// <param name="path">The absolute or relative path.</param>
    /// <returns>The saved prompt template, or the default template when the file cannot be read.</returns>
    private static string _LoadPrompt(string path)
    {
        try
        {
            return File.Exists(path) ? File.ReadAllText(path) : DEFAULT_PROMPT_TEMPLATE;
        }
        catch(IOException) { return DEFAULT_PROMPT_TEMPLATE; }
        catch(UnauthorizedAccessException) { return DEFAULT_PROMPT_TEMPLATE; }
    }


    /// <summary>Checks whether the specified attachment name is valid.</summary>
    /// <param name="name">The name to use.</param>
    /// <returns>Whether the name satisfies the attachment naming rules.</returns>
    private static bool _IsValidAttachmentName(string name)
    {
        if(string.IsNullOrWhiteSpace(name) || !char.IsLetter(name[0])) { return false; }

        return name.All(i => char.IsLetterOrDigit(i) || i is '_' or '-');
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // private methods                                                                                                  //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Gets and validates the name for a new attachment.</summary>
    /// <param name="attacher">The attacher used to create the attachment.</param>
    /// <param name="requestedName">The requested attachment name, or null to generate one.</param>
    /// <returns>A valid, unused attachment name.</returns>
    private string _GetAttachmentName(IAttacher attacher, string? requestedName)
    {
        string name = string.IsNullOrWhiteSpace(requestedName) ? GetAvailableAttachmentName(attacher.Key) : requestedName;

        if(!_IsValidAttachmentName(name)) { throw new ArgumentException($"'{name}' is not a valid attachment name.", nameof(requestedName)); }
        if(_Attachments.ContainsKey(name)) { throw new InvalidOperationException($"An attachment named '{name}' already exists."); }

        return name;
    }


    /// <summary>Registers an initialized adapter and directory as an attachment.</summary>
    /// <param name="name">The name to use.</param>
    /// <param name="attacher">The attacher used to create the attachment.</param>
    /// <param name="adapter">The adapter that owns the element.</param>
    /// <param name="directory">The initial directory of the attachment.</param>
    /// <returns>The registered attachment.</returns>
    private Attachment _RegisterAttachment(string name, IAttacher attacher, IAdapter adapter, IDirectory directory)
    {
        Attachment attachment = new(name, attacher, adapter, directory);
        _Attachments.Add(attachment.Name, attachment);

        if(_CurrentAttachment is null)
        {
            _CurrentAttachment = attachment;
            _CurrentDirectory = directory;
        }

        return attachment;
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // private static methods                                                                                           //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Gets the directory portion preceding the specified separator.</summary>
    /// <param name="path">The absolute or relative path.</param>
    /// <param name="separator">The index of the final path separator.</param>
    /// <returns>The directory portion of the path.</returns>
    private static string _GetDirectoryPath(string path, int separator)
    {
        int attachmentSeparator = path.IndexOf("::", StringComparison.Ordinal);
        bool isProviderRoot = separator == 0 || (attachmentSeparator >= 0 && separator == attachmentSeparator + 2);
        bool isDriveRoot = separator >= 2 && (path[separator - 1] == ':') && char.IsLetter(path[separator - 2]);

        return (isProviderRoot || isDriveRoot) ? path[..(separator + 1)] : path[..separator];
    }


    /// <summary>Splits a wildcard path into its parent path and final filter.</summary>
    /// <param name="path">The absolute or relative path.</param>
    /// <returns>The parent-directory path and final wildcard filter.</returns>
    private static (string DirectoryPath, string Filter) _SplitWildcardPath(string path)
    {
        int separator = Math.Max(path.LastIndexOf('/'), path.LastIndexOf('\\'));
        string directoryPath;
        string filter;

        if(separator < 0)
        {
            int attachmentSeparator = path.IndexOf("::", StringComparison.Ordinal);
            if(attachmentSeparator >= 0)
            {
                directoryPath = path[..(attachmentSeparator + 2)];
                filter = path[(attachmentSeparator + 2)..];
            }
            else
            {
                directoryPath = ".";
                filter = path;
            }
        }
        else
        {
            directoryPath = _GetDirectoryPath(path, separator);
            filter = path[(separator + 1)..];
        }

        if(ContainsWildcards(directoryPath)) { throw new ArgumentException("Wildcards are supported only in the final path component.", nameof(path)); }
        if(string.IsNullOrWhiteSpace(filter)) { throw new ArgumentException($"Invalid wildcard path '{path}'.", nameof(path)); }

        return (directoryPath, filter);
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // internal methods                                                                                                 //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Checks whether an element is an attachment's entry directory.</summary>
    /// <param name="attachment">The attachment to check.</param>
    /// <param name="element">The element to check.</param>
    /// <returns>Returns <c>true</c> if the element is the attachment's entry directory, otherwise returns <c>false</c>.</returns>
    internal bool _IsAttachmentEntry(Attachment attachment, IElement element)
    {
        ArgumentNullException.ThrowIfNull(attachment);
        ArgumentNullException.ThrowIfNull(element);

        return ReferenceEquals(attachment.EntryDirectory, element) || string.Equals(attachment.EntryDirectory.Path, element.Path, StringComparison.Ordinal);
    }


    /// <summary>Checks whether an element is the current directory or one of its ancestors.</summary>
    /// <param name="attachment">The attachment to check.</param>
    /// <param name="element">The element to check.</param>
    /// <returns>Returns <c>true</c> if the element is the current directory or one of its ancestors, otherwise returns <c>false</c>.</returns>
    internal bool _IsCurrentDirectoryOrAncestor(Attachment attachment, IElement element)
    {
        ArgumentNullException.ThrowIfNull(attachment);
        ArgumentNullException.ThrowIfNull(element);

        if(element is not IDirectory || !ReferenceEquals(attachment, _CurrentAttachment)) { return false; }

        IDirectory? current = _CurrentDirectory;
        while(current is not null)
        {
            if(ReferenceEquals(current, element) || string.Equals(current.Path, element.Path, StringComparison.Ordinal)) { return true; }

            current = current.Parent;
        }

        return false;
    }


    /// <summary>Advances the command number.</summary>
    internal void _AdvanceCommandNumber()
    {
        CommandNumber = checked(CommandNumber + 1);
    }


    /// <summary>Adds a command line to the interactive session history.</summary>
    /// <param name="commandLine">The command line to add.</param>
    internal void _AddHistory(string commandLine)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(commandLine);

        _History.Add(commandLine);
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // public properties                                                                                                //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Gets the available attachers.</summary>
    public IReadOnlyList<IAttacher> Attachers
    {
        get { return _Attachers; }
    }


    /// <summary>Gets the available shell commands.</summary>
    public IReadOnlyList<IShellCommand> Commands
    {
        get { return _Commands; }
    }


    /// <summary>Gets the attached file systems.</summary>
    public IReadOnlyCollection<Attachment> Attachments
    {
        get { return _Attachments.Values; }
    }


    /// <summary>Gets the current attachment, or null if no file system is attached.</summary>
    public Attachment? CurrentAttachment
    {
        get { return _CurrentAttachment; }
    }


    /// <summary>Gets the current directory, or null if no file system is attached.</summary>
    public IDirectory? CurrentDirectory
    {
        get { return _CurrentDirectory; }
    }


    /// <summary>Gets the command history of the current interactive session.</summary>
    public IReadOnlyList<string> History
    {
        get { return _History; }
    }


    /// <summary>Gets the reader used for interactive shell input.</summary>
    public TextReader Input
    {
        get; internal set;
    }


    /// <summary>Gets the writer used for normal shell output.</summary>
    public TextWriter Output
    {
        get;
    }


    /// <summary>Gets the writer used for shell errors.</summary>
    public TextWriter Error
    {
        get;
    }


    /// <summary>Gets whether the shell should terminate.</summary>
    public bool ExitRequested
    {
        get; private set;
    }


    /// <summary>Gets the current command number.</summary>
    public long CommandNumber
    {
        get; private set;
    } = 1;


    /// <summary>Gets the current prompt template.</summary>
    public string PromptTemplate
    {
        get { return _PromptTemplate; }
    }


    /// <summary>Gets the current shell prompt.</summary>
    public string Prompt
    {
        get
        {
            if(_PromptTemplate == DEFAULT_PROMPT_TEMPLATE && (_CurrentAttachment is null || _CurrentDirectory is null)) { return "> "; }

            string prompt = _PromptTemplate.Replace(ATTACHMENT_PROMPT_TOKEN, _CurrentAttachment?.Name ?? string.Empty, StringComparison.Ordinal)
                                           .Replace(CURRENT_DIRECTORY_PROMPT_TOKEN, _CurrentDirectory?.Path ?? string.Empty, StringComparison.Ordinal)
                                           .Replace(COMMAND_NUMBER_PROMPT_TOKEN, CommandNumber.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal);

            if(prompt.Length == 0 || !char.IsWhiteSpace(prompt[^1])) { prompt += " "; }

            return prompt;
        }
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // public methods                                                                                                   //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Gets an attacher by its key.</summary>
    /// <param name="key">The key of the attacher.</param>
    /// <returns>Returns the attacher if found, otherwise returns <c>null</c>.</returns>
    public IAttacher? GetAttacher(string key)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);

        return _AttacherLookup.TryGetValue(key, out IAttacher? attacher) ? attacher : null;
    }


    /// <summary>Gets a shell command by its name.</summary>
    /// <param name="name">The name of the shell command.</param>
    /// <returns>Returns the shell command if found, otherwise returns <c>null</c>.</returns>
    public IShellCommand? GetCommand(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        return _CommandLookup.TryGetValue(name, out IShellCommand? command) ? command : null;
    }


    /// <summary>Gets an attachment by its name.</summary>
    /// <param name="name">The name of the attachment.</param>
    /// <returns>Returns the attachment if found, otherwise returns <c>null</c>.</returns>
    public Attachment? GetAttachment(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        return _Attachments.TryGetValue(name, out Attachment? attachment) ? attachment : null;
    }


    /// <summary>Attaches a file system.</summary>
    /// <param name="adapterKey">The adapter key.</param>
    /// <param name="name">The requested attachment name, or null to generate one.</param>
    /// <param name="arguments">The adapter-specific arguments.</param>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>Returns the attachment created.</returns>
    public async Task<Attachment> AttachAsync(string adapterKey, string? name, IReadOnlyList<string> arguments, CancellationToken cancellationToken = default)
    {
        _ThrowIfDisposed();
        ArgumentException.ThrowIfNullOrWhiteSpace(adapterKey);
        ArgumentNullException.ThrowIfNull(arguments);
        cancellationToken.ThrowIfCancellationRequested();

        IAttacher attacher = GetAttacher(adapterKey) ?? throw new ArgumentException($"Unknown adapter '{adapterKey}'.", nameof(adapterKey));

        string attachmentName = _GetAttachmentName(attacher, name);
        (IAdapter adapter, IDirectory directory) = await attacher.AttachAsync(arguments, this, cancellationToken).ConfigureAwait(false);

        try
        {
            return _RegisterAttachment(attachmentName, attacher, adapter, directory);
        }
        catch
        {
            if(adapter is IDisposable disposable) { disposable.Dispose(); }
            throw;
        }
    }


    /// <summary>Attaches a file system from a persisted configuration.</summary>
    /// <param name="attacher">The attacher corresponding to the configuration.</param>
    /// <param name="name">The requested attachment name, or null to generate one.</param>
    /// <param name="config">The attachment configuration.</param>
    /// <returns>Returns the attachment created.</returns>
    public Attachment Attach(IAttacher attacher, string? name, AttachConfig config)
    {
        _ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(attacher);
        ArgumentNullException.ThrowIfNull(config);

        if(!string.Equals(attacher.Key, config.AdapterKey, StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException($"Configuration for adapter '{config.AdapterKey}' cannot be loaded by adapter '{attacher.Key}'.", nameof(config));
        }

        string attachmentName = _GetAttachmentName(attacher, name);
        IAdapter adapter = config.CreateAdapter();

        try
        {
            IDirectory directory = adapter.OpenDirectory(config.InitialPath);
            return _RegisterAttachment(attachmentName, attacher, adapter, directory);
        }
        catch
        {
            if(adapter is IDisposable disposable) { disposable.Dispose(); }
            throw;
        }
    }


    /// <summary>Gets an available attachment name for the specified adapter key.</summary>
    /// <param name="adapterKey">The adapter key.</param>
    /// <returns>Returns an available attachment name.</returns>
    public string GetAvailableAttachmentName(string adapterKey)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(adapterKey);

        if(!_Attachments.ContainsKey(adapterKey)) { return adapterKey; }

        for(int i = 2; ; i++)
        {
            string name = adapterKey + i;
            if(!_Attachments.ContainsKey(name)) { return name; }
        }
    }


    /// <summary>Detaches a file system.</summary>
    /// <param name="name">The attachment name.</param>
    /// <returns>Returns the attachment removed.</returns>
    public Attachment Detach(string name)
    {
        _ThrowIfDisposed();

        Attachment attachment = GetAttachment(name) ?? throw new ArgumentException($"Unknown attachment '{name}'.", nameof(name));

        if(ReferenceEquals(attachment, _CurrentAttachment)) { throw new InvalidOperationException($"Cannot detach '{attachment.Name}' because it contains the current directory."); }

        _Attachments.Remove(attachment.Name);
        _DisposeAttachment(attachment);
        return attachment;
    }


    /// <summary>Sets and persists the prompt template.</summary>
    /// <param name="template">The new prompt template.</param>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    public async Task SetPromptAsync(string template, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(template);

        string? directory = Path.GetDirectoryName(_PromptFilePath);
        if(!string.IsNullOrEmpty(directory)) { Directory.CreateDirectory(directory); }

        await File.WriteAllTextAsync(_PromptFilePath, template, cancellationToken).ConfigureAwait(false);

        _PromptTemplate = template;
    }


    /// <summary>Reads an interactive input line after displaying a prompt.</summary>
    /// <param name="prompt">The prompt to display.</param>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>Returns the line read, or null if the end of the input stream is reached.</returns>
    public async Task<string?> ReadLineAsync(string prompt, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(prompt);

        Output.Write(prompt);
        await Output.FlushAsync().ConfigureAwait(false);

        return await Input.ReadLineAsync(cancellationToken).ConfigureAwait(false);
    }


    /// <summary>Reads a password without displaying the entered characters.</summary>
    /// <param name="prompt">The prompt to display.</param>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>Returns the password entered, or null if the end of the input stream is reached.</returns>
    public async Task<string?> ReadPasswordAsync(string prompt, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(prompt);

        Output.Write(prompt);
        await Output.FlushAsync().ConfigureAwait(false);

        if(!ReferenceEquals(Input, Console.In) || Console.IsInputRedirected)
        {
            return await Input.ReadLineAsync(cancellationToken).ConfigureAwait(false);
        }

        StringBuilder password = new();
        while(true)
        {
            cancellationToken.ThrowIfCancellationRequested();

            ConsoleKeyInfo key = Console.ReadKey(intercept: true);
            if(key.Key == ConsoleKey.Enter)
            {
                Output.WriteLine();
                await Output.FlushAsync().ConfigureAwait(false);
                return password.ToString();
            }

            if(key.Key == ConsoleKey.Backspace)
            {
                if(password.Length > 0) { password.Length--; }
                continue;
            }

            if(key.Key == ConsoleKey.C && (key.Modifiers & ConsoleModifiers.Control) != 0)
            {
                Output.WriteLine();
                throw new OperationCanceledException(cancellationToken);
            }

            if(!char.IsControl(key.KeyChar)) { password.Append(key.KeyChar); }
        }
    }


    /// <summary>Writes adapter-specific interactive information.</summary>
    /// <param name="value">The text to write.</param>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>Returns a task that represents the asynchronous write operation.</returns>
    public async Task WriteLineAsync(string value, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(value);
        cancellationToken.ThrowIfCancellationRequested();

        await Output.WriteLineAsync(value).ConfigureAwait(false);
        await Output.FlushAsync().ConfigureAwait(false);
    }


    /// <summary>Resets and persists the prompt template's default value.</summary>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>Returns a task that represents the asynchronous operation.</returns>
    public Task ResetPromptAsync(CancellationToken cancellationToken = default)
    {
        return SetPromptAsync(DEFAULT_PROMPT_TEMPLATE, cancellationToken);
    }


    /// <summary>Clears the command history of the current interactive session.</summary>
    public void ClearHistory()
    {
        _History.Clear();
    }


    /// <summary>Changes the current directory.</summary>
    /// <param name="path">The shell path to resolve.</param>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>Returns a task that represents the asynchronous operation. The task result contains the resolved directory.</returns>
    public async Task<IDirectory> ChangeDirectoryAsync(string path, CancellationToken cancellationToken = default)
    {
        IReadOnlyList<(Attachment Attachment, IElement Element)> matches = await ResolveElementsAsync(path, cancellationToken).ConfigureAwait(false);

        if(matches.Count != 1) { throw new InvalidOperationException( $"Path '{path}' matches {matches.Count} elements; exactly one directory is required."); }

        Attachment attachment = matches[0].Attachment;
        IDirectory directory = matches[0].Element as IDirectory ?? throw new DirectoryNotFoundException($"'{path}' is not a directory.");

        _CurrentAttachment = attachment;
        _CurrentDirectory = directory;

        return directory;
    }


    /// <summary>Resolves a shell path to an attachment and element.</summary>
    /// <param name="path">The shell path to resolve.</param>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>Returns a task that represents the asynchronous operation. The task result contains the resolved attachment and element.</returns>
    public async Task<(Attachment Attachment, IElement Element)> ResolveElementAsync(string path, CancellationToken cancellationToken = default)
    {
        (Attachment Attachment, IElement Element)? resolved = await TryResolveElementAsync(path, cancellationToken).ConfigureAwait(false);

        return resolved ?? throw new FileNotFoundException($"Element '{path}' was not found.", path);
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // public static methods                                                                                            //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Checks whether a shell path contains wildcard characters.</summary>
    /// <param name="path">The shell path to check.</param>
    /// <returns>Returns <c>true</c> if the path contains wildcard characters, otherwise returns <c>false</c>.</returns>
    public static bool ContainsWildcards(string path)
    {
        ArgumentNullException.ThrowIfNull(path);

        return path.IndexOf('*') >= 0 || path.IndexOf('?') >= 0;
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // public methods                                                                                                   //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Resolves a shell path that may contain wildcards.</summary>
    /// <param name="path">The shell path to resolve.</param>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>Returns a task that represents the asynchronous operation. The task result contains the elements matching the path.</returns>
    public async Task<IReadOnlyList<(Attachment Attachment, IElement Element)>> ResolveElementsAsync(string path, CancellationToken cancellationToken = default)
    {
        IReadOnlyList<(Attachment Attachment, IElement Element)> resolved = await TryResolveElementsAsync(path, cancellationToken).ConfigureAwait(false);

        if(resolved.Count > 0) { return resolved; }
        string message = ContainsWildcards(path) ? $"No elements match '{path}'." : $"Element '{path}' was not found.";

        throw new FileNotFoundException(message, path);
    }


    /// <summary>Tries to resolve a shell path that may contain wildcards.</summary>
    /// <param name="path">The shell path to resolve.</param>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>Returns a task that represents the asynchronous operation. The task result contains the elements matching the path, or an empty list if no elements match.</returns>
    public async Task<IReadOnlyList<(Attachment Attachment, IElement Element)>> TryResolveElementsAsync(string path, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        if(!ContainsWildcards(path))
        {
            (Attachment Attachment, IElement Element)? resolved = await TryResolveElementAsync(path, cancellationToken).ConfigureAwait(false);

            return resolved.HasValue ? new[] { resolved.Value } : Array.Empty<(Attachment Attachment, IElement Element)>();
        }

        (string directoryPath, string filter) = _SplitWildcardPath(path);
        (Attachment Attachment, IElement Element)? parent = await TryResolveElementAsync(directoryPath, cancellationToken).ConfigureAwait(false);

        if(!parent.HasValue) { return Array.Empty<(Attachment Attachment, IElement Element)>(); }

        Attachment attachment = parent.Value.Attachment;
        IDirectory directory = parent.Value.Element as IDirectory ?? throw new DirectoryNotFoundException($"'{directoryPath}' is not a directory.");
        IReadOnlyList<IElement> elements = await directory.GetElementsAsync(filter, cancellationToken).ConfigureAwait(false);

        return elements.OrderBy(i => i.Name, StringComparer.OrdinalIgnoreCase).ThenBy(i => i.Name, StringComparer.Ordinal).Select(i => (Attachment: attachment, Element: i)).ToArray();
    }


    /// <summary>Tries to resolve a shell path to an attachment and element.</summary>
    /// <param name="path">The shell path to resolve.</param>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>Returns a task that represents the asynchronous operation. The task result contains the resolved attachment and element, or null if the element does not exist.</returns>
    public async Task<(Attachment Attachment, IElement Element)?> TryResolveElementAsync(string path,CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        if(ContainsWildcards(path)) { throw new ArgumentException( "Wildcards are not allowed where exactly one element is required.", nameof(path)); }

        int separator = path.IndexOf("::", StringComparison.Ordinal);
        Attachment attachment;
        IDirectory start;
        string elementPath;

        if(separator >= 0)
        {
            string attachmentName = path[..separator];
            attachment = GetAttachment(attachmentName) ?? throw new ArgumentException($"Unknown attachment '{attachmentName}'.", nameof(path));

            start = attachment.EntryDirectory;
            elementPath = path[(separator + 2)..];
        }
        else
        {
            attachment = _CurrentAttachment ?? throw new InvalidOperationException("No file system is attached.");
            start = _CurrentDirectory ?? throw new InvalidOperationException("No current directory is available.");
            elementPath = path;
        }

        if(string.IsNullOrEmpty(elementPath) || elementPath == ".") { return (attachment, start); }
        if(elementPath == "..") { return (attachment, start.Parent ?? start); }

        IElement? element = await start.TryGetElementAsync(elementPath, cancellationToken).ConfigureAwait(false);

        return element is null ? null : (attachment, element);
    }


    /// <summary>Resolves the parent directory and final name of a shell path.</summary>
    /// <param name="path">The shell path to resolve.</param>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>Returns a task that represents the asynchronous operation. The task result contains the resolved attachment, directory, and final name.</returns>
    public async Task<(Attachment Attachment, IDirectory Directory, string Name)> ResolveParentAsync(string path, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        if(ContainsWildcards(path)) { throw new ArgumentException( "Wildcards are not allowed in destination or creation paths.", nameof(path));}

        int separator = Math.Max(path.LastIndexOf('/'), path.LastIndexOf('\\'));
        string parentPath;
        string name;

        if(separator >= 0)
        {
            parentPath = _GetDirectoryPath(path, separator);
            name = path[(separator + 1)..];
        }
        else
        {
            int attachmentSeparator = path.IndexOf("::", StringComparison.Ordinal);
            if(attachmentSeparator >= 0)
            {
                parentPath = path[..(attachmentSeparator + 2)];
                name = path[(attachmentSeparator + 2)..];
            }
            else
            {
                parentPath = ".";
                name = path;
            }
        }

        if(string.IsNullOrWhiteSpace(name) || name is "." or "..") { throw new ArgumentException($"'{path}' does not contain a valid element name.", nameof(path)); }

        (Attachment attachment, IDirectory directory) = await ResolveDirectoryAsync(parentPath, cancellationToken).ConfigureAwait(false);

        return (attachment, directory, name);
    }


    /// <summary>Resolves a shell path to an attachment and directory.</summary>
    /// <param name="path">The shell path to resolve.</param>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>Returns a task that represents the asynchronous operation. The task result contains the resolved attachment and directory.</returns>
    public async Task<(Attachment Attachment, IDirectory Directory)> ResolveDirectoryAsync(string path, CancellationToken cancellationToken = default)
    {
        (Attachment attachment, IElement element) = await ResolveElementAsync(path, cancellationToken).ConfigureAwait(false);

        IDirectory directory = element as IDirectory ?? throw new DirectoryNotFoundException($"'{path}' is not a directory.");

        return (attachment, directory);
    }


    /// <summary>Requests termination of the shell interpreter.</summary>
    public void RequestExit()
    {
        ExitRequested = true;
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // [interface] IDisposable                                                                                          //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Disposes all adapters that are still attached to this context.</summary>
    public void Dispose()
    {
        if(_Disposed) { return; }
        _Disposed = true;

        Attachment[] attachments = _Attachments.Values.ToArray();
        _Attachments.Clear();
        _CurrentAttachment = null;
        _CurrentDirectory = null;

        List<Exception> exceptions = new();
        foreach(Attachment i in attachments)
        {
            try
            {
                _DisposeAttachment(i);
            }
            catch(Exception ex) { exceptions.Add(ex); }
        }

        if(exceptions.Count > 0) { throw new AggregateException("One or more attached adapters could not be disposed.", exceptions); }
    }
}
