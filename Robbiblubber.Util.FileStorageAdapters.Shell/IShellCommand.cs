namespace Robbiblubber.Util.FileStorageAdapters.Shell;



/// <summary>Represents a shell command.</summary>
public interface IShellCommand
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // public properties                                                                                                //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Gets the command name.</summary>
    public string Name { get; }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // public methods                                                                                                   //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Executes the command.</summary>
    /// <param name="context">The current shell context.</param>
    /// <param name="args">The command-line arguments.</param>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>Returns a task that represents the asynchronous operation.</returns>
    public Task ExecuteAsync(ShellContext context, string[] args, CancellationToken cancellationToken = default);


    /// <summary>Prints the help information for the command.</summary>
    /// <param name="output">The writer to print the help to, or null to use the standard output.</param>
    public void PrintHelp(TextWriter? output = null);
}
