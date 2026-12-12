namespace ExifScrubber.Core.IO;

/// <summary>
/// Writes the new contents to a temporary file in the same folder, flushes it to disk and then
/// swaps it in with <see cref="File.Replace(string, string, string?, bool)"/>, which keeps the
/// original file's ACLs, attributes and creation time. A failure never leaves a half-written image.
/// </summary>
public sealed class AtomicFileRewriter : IFileRewriter
{
    private const int BufferSize = 81920;
    private readonly int _replaceAttempts;
    private readonly TimeSpan _retryDelay;

    public AtomicFileRewriter()
        : this(replaceAttempts: 5, retryDelay: TimeSpan.FromMilliseconds(200))
    {
    }

    /// <param name="replaceAttempts">Attempts made when the file is briefly locked, e.g. by the thumbnail cache.</param>
    public AtomicFileRewriter(int replaceAttempts, TimeSpan retryDelay)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(replaceAttempts, 1);
        _replaceAttempts = replaceAttempts;
        _retryDelay = retryDelay;
    }

    public void Rewrite(string path, Action<Stream, Stream> transform)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        ArgumentNullException.ThrowIfNull(transform);

        string fullPath = Path.GetFullPath(path);
        string directory = Path.GetDirectoryName(fullPath) ?? throw new IOException($"Invalid path: {path}");
        string tempPath = Path.Combine(directory, $"~{Path.GetFileName(fullPath)}.{Guid.NewGuid():N}.tmp");

        try
        {
            using (var source = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.Read, BufferSize))
            using (var destination = new FileStream(tempPath, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, BufferSize))
            {
                transform(source, destination);
                destination.Flush(flushToDisk: true);
            }

            ReplaceWithRetry(tempPath, fullPath);
        }
        catch
        {
            TryDelete(tempPath);
            throw;
        }
    }

    private void ReplaceWithRetry(string tempPath, string fullPath)
    {
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                File.Replace(tempPath, fullPath, destinationBackupFileName: null, ignoreMetadataErrors: true);
                return;
            }
            catch (IOException) when (attempt < _replaceAttempts)
            {
                Thread.Sleep(_retryDelay);
            }
        }
    }

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
