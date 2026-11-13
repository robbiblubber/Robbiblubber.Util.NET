namespace Robbiblubber.Util.FileStorageAdapters;



/// <summary>This interface provides interactive input required while attaching a file system.</summary>
public interface IAttachInteraction
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // public methods                                                                                                   //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Reads an input line after displaying a prompt.</summary>
    /// <param name="prompt">The prompt to display.</param>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>The entered line, or null when the input has ended.</returns>
    public Task<string?> ReadLineAsync(string prompt, CancellationToken cancellationToken = default);


    /// <summary>Reads a password without displaying the entered characters.</summary>
    /// <param name="prompt">The prompt to display.</param>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>The entered password, or null when the input has ended.</returns>
    public Task<string?> ReadPasswordAsync(string prompt, CancellationToken cancellationToken = default);


    /// <summary>Writes adapter-specific interactive information.</summary>
    /// <param name="value">The text to write.</param>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    public Task WriteLineAsync(string value, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Console.Out.WriteLine(value);
        return Task.CompletedTask;
    }
}
