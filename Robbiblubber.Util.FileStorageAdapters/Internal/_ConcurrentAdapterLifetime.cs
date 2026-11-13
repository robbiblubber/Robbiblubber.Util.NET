namespace Robbiblubber.Util.FileStorageAdapters.Internal;



/// <summary>Coordinates concurrent operations with exactly-once resource disposal.</summary>
internal sealed class _ConcurrentAdapterLifetime
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // private members                                                                                                  //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Protects admission, the active count and the closing state.</summary>
    private readonly object _Sync = new();

    /// <summary>Completes when closing has started and all operations have left.</summary>
    private readonly TaskCompletionSource<bool> _Drained = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Contains the shared disposal result.</summary>
    private readonly TaskCompletionSource<bool> _Closed = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>The number of admitted operations.</summary>
    private int _Active;

    /// <summary>Whether admission has been closed.</summary>
    private bool _Closing;



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // internal methods                                                                                                 //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Admits an operation unless resource disposal has started.</summary>
    /// <param name="adapter">The adapter reported in a disposal exception.</param>
    /// <returns>A lease that must be disposed after the operation and its streams have finished.</returns>
    internal IDisposable _Enter(object adapter)
    {
        lock(_Sync)
        {
            ObjectDisposedException.ThrowIf(_Closing, adapter);
            _Lease lease = new(this);
            _Active++;
            return lease;
        }
    }


    /// <summary>Checks whether resource disposal has started without admitting an operation.</summary>
    /// <param name="adapter">The adapter reported in a disposal exception.</param>
    internal void _ThrowIfClosing(object adapter)
    {
        lock(_Sync)
        {
            ObjectDisposedException.ThrowIf(_Closing, adapter);
        }
    }


    /// <summary>Stops admission and disposes resources once all admitted operations have finished.</summary>
    /// <param name="close">The action that disposes the resources.</param>
    /// <returns>The shared task representing completion or failure of resource disposal.</returns>
    internal Task _CloseAsync(Action close)
    {
        lock(_Sync)
        {
            if(_Closing) { return _Closed.Task; }
            _Closing = true;
            if(_Active == 0) { _Drained.TrySetResult(true); }
        }

        _ = _CloseCoreAsync(close);
        return _Closed.Task;
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // private methods                                                                                                  //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Releases one admitted operation.</summary>
    private void _Exit()
    {
        lock(_Sync)
        {
            _Active--;
            if(_Closing && _Active == 0) { _Drained.TrySetResult(true); }
        }
    }


    /// <summary>Waits for all operations and publishes the disposal result.</summary>
    /// <param name="close">The action that disposes the resources.</param>
    /// <returns>A task representing the disposal worker.</returns>
    private async Task _CloseCoreAsync(Action close)
    {
        try
        {
            await _Drained.Task.ConfigureAwait(false);
            close();
            _Closed.TrySetResult(true);
        }
        catch(Exception ex)
        {
            _Closed.TrySetException(ex);
        }
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // [class] _Lease                                                                                                   //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Represents exactly one admitted operation.</summary>
    private sealed class _Lease: IDisposable
    {
        //////////////////////////////////////////////////////////////////////////////////////////////////////////////////
        // private members                                                                                              //
        //////////////////////////////////////////////////////////////////////////////////////////////////////////////////

        /// <summary>The owner, or null after the lease has been released.</summary>
        private _ConcurrentAdapterLifetime? _Owner;



        //////////////////////////////////////////////////////////////////////////////////////////////////////////////////
        // constructors                                                                                                 //
        //////////////////////////////////////////////////////////////////////////////////////////////////////////////////

        /// <summary>Creates a lease for an admitted operation.</summary>
        /// <param name="owner">The lifetime coordinator.</param>
        public _Lease(_ConcurrentAdapterLifetime owner)
        {
            _Owner = owner;
        }



        //////////////////////////////////////////////////////////////////////////////////////////////////////////////////
        // [interface] IDisposable                                                                                      //
        //////////////////////////////////////////////////////////////////////////////////////////////////////////////////

        /// <summary>Releases the operation exactly once.</summary>
        public void Dispose()
        {
            Interlocked.Exchange(ref _Owner, null)?._Exit();
        }
    }
}
