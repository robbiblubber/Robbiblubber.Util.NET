namespace Robbiblubber.Util.FileStorageAdapters.Internal;



/// <summary>Coordinates closing a serialized adapter with its active client operation.</summary>
internal sealed class _AdapterLifetime
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // private members                                                                                                  //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Whether closing has started.</summary>
    private int _Closing;

    /// <summary>The shared result of resource disposal.</summary>
    private readonly TaskCompletionSource<bool> _Closed = new(TaskCreationOptions.RunContinuationsAsynchronously);



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // public methods                                                                                                   //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Rejects client access once closing has started. Call while holding the client gate.</summary>
    /// <param name="adapter">The adapter reported in the exception.</param>
    public void ThrowIfClosing(object adapter)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _Closing) != 0, adapter);
    }


    /// <summary>Closes exactly once after the active operation releases the gate.</summary>
    /// <param name="gate">The semaphore serializing client access.</param>
    /// <param name="close">The action that disposes the client.</param>
    /// <returns>The shared task representing resource disposal.</returns>
    public Task CloseAsync(SemaphoreSlim gate, Action close)
    {
        if(Interlocked.CompareExchange(ref _Closing, 1, 0) == 0)
        {
            _ = _CloseCoreAsync(gate, close);
        }
        return _Closed.Task;
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // private methods                                                                                                  //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Waits for the client gate and publishes the disposal result.</summary>
    /// <param name="gate">The semaphore serializing client access.</param>
    /// <param name="close">The action that disposes the client.</param>
    /// <returns>A task representing the disposal worker.</returns>
    private async Task _CloseCoreAsync(SemaphoreSlim gate, Action close)
    {
        try
        {
            await gate.WaitAsync().ConfigureAwait(false);
            try { close(); }
            finally { gate.Release(); }
            _Closed.TrySetResult(true);
        }
        catch(Exception exception)
        {
            _Closed.TrySetException(exception);
        }
        // The gate remains usable so queued callers can wake and observe closing.
    }
}
