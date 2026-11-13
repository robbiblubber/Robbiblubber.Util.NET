namespace Robbiblubber.Util.FileStorageAdapters.Internal;



/// <summary>A read-only, seekable download snapshot backed by an automatically deleted temporary file.</summary>
internal sealed class _BufferedReadStream: Stream
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // private members                                                                                                  //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>The temporary file backing the snapshot.</summary>
    private readonly FileStream _Stream;



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // constructors                                                                                                     //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Creates a snapshot backed by a completed download.</summary>
    /// <param name="stream">The temporary file positioned at its beginning.</param>
    private _BufferedReadStream(FileStream stream)
    {
        _Stream = stream;
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // public static methods                                                                                            //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Downloads completely and closes the remote stream before returning a local snapshot.</summary>
    /// <param name="open">Opens the remote source stream.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>The completed, read-only snapshot.</returns>
    public static Task<Stream> CreateAsync(Func<CancellationToken, Task<Stream>> open, CancellationToken cancellationToken)
    {
        return CreateAsync(async (destination, token) =>
        {
            await using Stream source = await open(token).ConfigureAwait(false);
            await source.CopyToAsync(destination, token).ConfigureAwait(false);
        }, cancellationToken);
    }


    /// <summary>Buffers a transfer that must finish before returning the snapshot.</summary>
    /// <param name="download">Writes the complete download to the temporary file.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>The completed, read-only snapshot.</returns>
    public static async Task<Stream> CreateAsync(Func<Stream, CancellationToken, Task> download, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        string path = Path.Combine(Path.GetTempPath(), "robbiblubber-read-" + Guid.NewGuid().ToString("N") + ".tmp");
        FileStreamOptions options = new()
        {
            Mode = FileMode.CreateNew,
            Access = FileAccess.ReadWrite,
            Share = FileShare.None,
            BufferSize = 81920,
            Options = FileOptions.Asynchronous | FileOptions.SequentialScan | FileOptions.DeleteOnClose
        };
        if(!OperatingSystem.IsWindows())
        {
            options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        }

        FileStream temporary = new(path, options);
        try
        {
            await download(temporary, cancellationToken).ConfigureAwait(false);
            await temporary.FlushAsync(cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            temporary.Position = 0;
            return new _BufferedReadStream(temporary);
        }
        catch
        {
            await temporary.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // [override] Stream                                                                                                //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Whether the snapshot can be read.</summary>
    public override bool CanRead
    {
        get { return _Stream.CanRead; }
    }


    /// <summary>Whether the snapshot can be repositioned.</summary>
    public override bool CanSeek
    {
        get { return _Stream.CanSeek; }
    }


    /// <summary>Always false because snapshots are read-only.</summary>
    public override bool CanWrite
    {
        get { return false; }
    }


    /// <summary>The length of the completed download.</summary>
    public override long Length
    {
        get { return _Stream.Length; }
    }


    /// <summary>The current position in the snapshot.</summary>
    public override long Position
    {
        get { return _Stream.Position; }
        set { _Stream.Position = value; }
    }



    /// <summary>Reads bytes from the snapshot.</summary>
    /// <param name="buffer">The destination buffer.</param>
    /// <param name="offset">The destination offset.</param>
    /// <param name="count">The maximum number of bytes to read.</param>
    /// <returns>The number of bytes read.</returns>
    public override int Read(byte[] buffer, int offset, int count)
    {
        return _Stream.Read(buffer, offset, count);
    }


    /// <summary>Reads bytes from the snapshot.</summary>
    /// <param name="buffer">The destination buffer.</param>
    /// <returns>The number of bytes read.</returns>
    public override int Read(Span<byte> buffer)
    {
        return _Stream.Read(buffer);
    }


    /// <summary>Reads bytes asynchronously.</summary>
    /// <param name="buffer">The destination buffer.</param>
    /// <param name="offset">The destination offset.</param>
    /// <param name="count">The maximum number of bytes to read.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>A task containing the number of bytes read.</returns>
    public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
    {
        return _Stream.ReadAsync(buffer, offset, count, cancellationToken);
    }


    /// <summary>Reads bytes asynchronously.</summary>
    /// <param name="buffer">The destination buffer.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>A task containing the number of bytes read.</returns>
    public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        return _Stream.ReadAsync(buffer, cancellationToken);
    }


    /// <summary>Repositions the snapshot.</summary>
    /// <param name="offset">The offset relative to the origin.</param>
    /// <param name="origin">The seek origin.</param>
    /// <returns>The new position.</returns>
    public override long Seek(long offset, SeekOrigin origin)
    {
        return _Stream.Seek(offset, origin);
    }


    /// <summary>Flushes the underlying file.</summary>
    public override void Flush()
    {
        _Stream.Flush();
    }


    /// <summary>Rejects changes to the snapshot length.</summary>
    /// <param name="value">The requested length.</param>
    public override void SetLength(long value)
    {
        throw new NotSupportedException();
    }


    /// <summary>Rejects writes to the snapshot.</summary>
    /// <param name="buffer">The source buffer.</param>
    /// <param name="offset">The source offset.</param>
    /// <param name="count">The number of bytes.</param>
    public override void Write(byte[] buffer, int offset, int count)
    {
        throw new NotSupportedException();
    }



    /// <summary>Closes the snapshot and removes its temporary storage.</summary>
    /// <param name="disposing">Whether managed resources should be disposed.</param>
    protected override void Dispose(bool disposing)
    {
        if(disposing) { _Stream.Dispose(); }
        base.Dispose(disposing);
    }


    /// <summary>Closes the snapshot and removes its temporary storage asynchronously.</summary>
    /// <returns>A task representing disposal.</returns>
    public override ValueTask DisposeAsync()
    {
        return _Stream.DisposeAsync();
    }
}
