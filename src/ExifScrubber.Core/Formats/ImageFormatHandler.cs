namespace ExifScrubber.Core.Formats;

/// <summary>
/// Template-method base for format handlers: validates the streams and rewinds the source
/// so that concrete handlers only implement the format specific parsing.
/// </summary>
public abstract class ImageFormatHandler : IImageFormatHandler
{
    public abstract string FormatName { get; }

    public abstract int SignatureLength { get; }

    public abstract bool IsMatch(ReadOnlySpan<byte> header);

    public MetadataKinds Detect(Stream source)
    {
        ArgumentNullException.ThrowIfNull(source);
        RequireSeekable(source, nameof(source));
        source.Position = 0;
        return DetectCore(source);
    }

    public void Strip(Stream source, Stream destination)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(destination);
        RequireSeekable(source, nameof(source));
        RequireSeekable(destination, nameof(destination));
        if (!destination.CanRead || !destination.CanWrite)
        {
            throw new ArgumentException("The destination stream must be readable and writable.", nameof(destination));
        }

        source.Position = 0;
        destination.SetLength(0);
        StripCore(source, destination);
        destination.Flush();
    }

    protected abstract MetadataKinds DetectCore(Stream source);

    protected abstract void StripCore(Stream source, Stream destination);

    private static void RequireSeekable(Stream stream, string name)
    {
        if (!stream.CanSeek)
        {
            throw new ArgumentException("The stream must be seekable.", name);
        }
    }
}
