namespace Robbiblubber.Util.FileStorageAdapters.Internal;



/// <summary>Stages local file writes before publishing their destination paths.</summary>
internal static class _LocalFileWriter
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // internal static methods                                                                                          //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Writes to a temporary file in the destination directory and publishes the completed file.</summary>
    /// <param name="path">The destination file path.</param>
    /// <param name="write">Writes the complete contents to the provided temporary stream and releases any owned source resources.</param>
    /// <param name="overwrite">Whether an existing destination file may be replaced.</param>
    /// <param name="cancellationToken">A cancellation token checked before staging and immediately before publication.</param>
    /// <returns>A task representing staging and publication of the file.</returns>
    /// <remarks>The destination directory must exist. Publication uses File.Replace for an existing destination or a non-overwriting File.Move for a new destination; there is no delete-and-copy fallback. Unix mode bits are retained for existing files. Ownership, extended attributes and ACL behavior depend on the platform. Existing hard links continue to reference the old file. Cancellation cannot undo an in-flight publication, and crash durability depends on the file system. Cleanup of temporary files after failure is best effort.</remarks>
    internal static async Task _WriteAsync(string path, Func<Stream, CancellationToken, Task> write, bool overwrite, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(write);
        cancellationToken.ThrowIfCancellationRequested();

        string fullPath = Path.GetFullPath(path);
        string directory = Path.GetDirectoryName(fullPath) ?? throw new ArgumentException("The destination has no parent directory.", nameof(path));
        if(Directory.Exists(fullPath)) { throw new IOException($"A directory named '{fullPath}' already exists."); }
        if(!overwrite && File.Exists(fullPath)) { throw new IOException($"File '{fullPath}' already exists."); }

        string temporaryPath = Path.Combine(directory, ".rush." + Guid.NewGuid().ToString("N"));
        FileStreamOptions options = new()
        {
            Mode = FileMode.CreateNew,
            Access = FileAccess.Write,
            Share = FileShare.None,
            BufferSize = 81920,
            Options = FileOptions.Asynchronous | FileOptions.SequentialScan
        };
        if(!OperatingSystem.IsWindows() && File.Exists(fullPath))
        {
            options.UnixCreateMode = File.GetUnixFileMode(fullPath);
        }

        bool temporaryCreated = false;
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            await using(FileStream destination = new(temporaryPath, options))
            {
                temporaryCreated = true;
                await write(destination, cancellationToken).ConfigureAwait(false);
                await destination.FlushAsync(cancellationToken).ConfigureAwait(false);
            }

            cancellationToken.ThrowIfCancellationRequested();
            if(overwrite && File.Exists(fullPath))
            {
                if(!OperatingSystem.IsWindows()) { File.SetUnixFileMode(temporaryPath, File.GetUnixFileMode(fullPath)); }
                cancellationToken.ThrowIfCancellationRequested();
                File.Replace(temporaryPath, fullPath, null);
            }
            else
            {
                // A concurrent create must fail rather than overwrite a file that appeared after the check.
                cancellationToken.ThrowIfCancellationRequested();
                File.Move(temporaryPath, fullPath, overwrite: false);
            }
            temporaryCreated = false;
        }
        finally
        {
            if(temporaryCreated)
            {
                try { File.Delete(temporaryPath); }
                catch(IOException) { }
                catch(UnauthorizedAccessException) { }
            }
        }
    }
}
