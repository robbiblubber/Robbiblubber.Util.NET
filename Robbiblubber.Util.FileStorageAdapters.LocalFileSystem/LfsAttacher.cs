namespace Robbiblubber.Util.FileStorageAdapters.LocalFileSystem;



/// <summary>This class provides an attacher for the local file system adapter.</summary>
public sealed class LfsAttacher: IConfigurableAttacher, IAttacher
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // [interface] IAttacher                                                                                            //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <inheritdoc />
    public string Key
    {
        get { return "lfs"; }
    }


    /// <inheritdoc />
    public Task<(IAdapter Adapter, IDirectory Directory)> AttachAsync(IReadOnlyList<string> arguments, IAttachInteraction interaction, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        ArgumentNullException.ThrowIfNull(interaction);
        cancellationToken.ThrowIfCancellationRequested();

        if(arguments.Count != 1) { throw new ArgumentException("The local file system adapter requires exactly one initial directory.", nameof(arguments)); }
        if(string.IsNullOrWhiteSpace(arguments[0])) { throw new ArgumentException("The initial directory must not be empty.", nameof(arguments)); }

        IAdapter adapter = new LfsAdapter();
        try
        {
            IDirectory directory = adapter.OpenDirectory(arguments[0]);
            return Task.FromResult<(IAdapter Adapter, IDirectory Directory)>((adapter, directory));
        }
        catch
        {
            if(adapter is IDisposable disposable) { disposable.Dispose(); }
            throw;
        }
    }


    /// <inheritdoc />
    public void PrintHelp(TextWriter? output = null)
    {
        output ??= Console.Out;

        output.WriteLine("Attaches a directory in the local file system.");
        output.WriteLine();
        output.WriteLine("Usage: attach lfs <path> [as <name>]");
        output.WriteLine();
        output.WriteLine("Arguments:");
        output.WriteLine("  path             Initial local directory.");
        output.WriteLine("  name             Optional attachment name.");
        output.WriteLine();
        output.WriteLine("Examples:");
        output.WriteLine("  attach lfs C:\\ as local");
        output.WriteLine("  attach lfs \"C:\\My Files\" as files");
        output.WriteLine("  attach lfs /home/alex as home");
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // [interface] IConfigurableAttacher                                                                                //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <inheritdoc />
    public AttachConfig CreateConfig(IAdapter adapter, IDirectory directory)
    {
        ArgumentNullException.ThrowIfNull(adapter);
        ArgumentNullException.ThrowIfNull(directory);

        if(adapter is not LfsAdapter) { throw new ArgumentException("The adapter is not a local file-system adapter.", nameof(adapter)); }
        if(directory is not LfsDirectory) { throw new ArgumentException("The directory is not a local file-system directory.", nameof(directory)); }

        return new LfsAttachConfig(directory.Path);
    }
}
