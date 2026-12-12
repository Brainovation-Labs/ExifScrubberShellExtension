namespace ExifScrubber.Core.IO;

/// <summary>Replaces a file's contents with a transformed copy.</summary>
public interface IFileRewriter
{
    /// <summary>
    /// Runs <paramref name="transform"/> from the current file (first stream) to a new seekable,
    /// read/write stream (second stream) and replaces the file with the result. The original file is
    /// left untouched if the transform throws.
    /// </summary>
    void Rewrite(string path, Action<Stream, Stream> transform);
}
