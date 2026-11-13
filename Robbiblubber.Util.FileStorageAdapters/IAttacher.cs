namespace Robbiblubber.Util.FileStorageAdapters;



/// <summary>Classes that create initialized adapter attachments implement this interface.</summary>
public interface IAttacher
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // public properties                                                                                                //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Gets the adapter key.</summary>
    public string Key { get; }


    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // public methods                                                                                                   //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Creates an adapter and opens its initial directory.</summary>
    /// <param name="arguments">The adapter-specific attachment arguments.</param>
    /// <param name="interaction">The interaction used to obtain additional values when necessary.</param>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>The initialized adapter and its initial directory.</returns>
    /// <remarks>
    /// The caller owns the returned adapter. If creating the initial directory fails after the adapter has been created,
    /// the implementation must dispose the adapter before propagating the exception when it implements
    /// <see cref="IDisposable"/>.
    /// </remarks>
    public Task<(IAdapter Adapter, IDirectory Directory)> AttachAsync(IReadOnlyList<string> arguments, IAttachInteraction interaction, CancellationToken cancellationToken = default);


    /// <summary>Prints help for the adapter-specific attachment arguments.</summary>
    /// <param name="output">The writer used for the help text.</param>
    public void PrintHelp(TextWriter? output = null);
}
