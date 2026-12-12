using ExifScrubber.Core.Formats.Jpeg;
using ExifScrubber.Core.Formats.Png;
using ExifScrubber.Core.Formats.Tiff;
using ExifScrubber.Core.Formats.WebP;

namespace ExifScrubber.Core.Formats;

/// <summary>
/// Registry of format handlers that sniffs a stream's signature to pick a handler.
/// New formats are supported by registering another <see cref="IImageFormatHandler"/>.
/// </summary>
public sealed class ImageFormatRegistry : IImageFormatResolver
{
    private readonly IImageFormatHandler[] _handlers;
    private readonly int _headerLength;

    public ImageFormatRegistry(IEnumerable<IImageFormatHandler> handlers)
    {
        ArgumentNullException.ThrowIfNull(handlers);
        _handlers = handlers.ToArray();
        if (_handlers.Length == 0)
        {
            throw new ArgumentException("At least one handler is required.", nameof(handlers));
        }

        _headerLength = _handlers.Max(h => h.SignatureLength);
    }

    public IReadOnlyList<IImageFormatHandler> Handlers => _handlers;

    /// <summary>Creates a registry containing every built-in format handler.</summary>
    public static ImageFormatRegistry CreateDefault() => new(
    [
        new JpegFormatHandler(),
        new PngFormatHandler(),
        new WebPFormatHandler(),
        new TiffFormatHandler(),
    ]);

    public IImageFormatHandler? Resolve(Stream source)
    {
        ArgumentNullException.ThrowIfNull(source);

        Span<byte> header = stackalloc byte[_headerLength];
        source.Position = 0;
        int read = source.ReadAtLeast(header, header.Length, throwOnEndOfStream: false);
        source.Position = 0;

        ReadOnlySpan<byte> available = header[..read];
        foreach (var handler in _handlers)
        {
            if (read >= handler.SignatureLength && handler.IsMatch(available))
            {
                return handler;
            }
        }

        return null;
    }
}
