namespace ExifScrubber.Core.Formats;

/// <summary>
/// Strategy for one image container format: recognises the format, reports which metadata it
/// carries and writes a copy of the image without that metadata.
/// </summary>
public interface IImageFormatHandler
{
    /// <summary>Human readable format name, e.g. "JPEG".</summary>
    string FormatName { get; }

    /// <summary>Number of leading bytes <see cref="IsMatch"/> needs to recognise the format.</summary>
    int SignatureLength { get; }

    /// <summary>Returns true when <paramref name="header"/> starts with this format's signature.</summary>
    bool IsMatch(ReadOnlySpan<byte> header);

    /// <summary>Reports the metadata present in <paramref name="source"/> (a seekable stream).</summary>
    MetadataKinds Detect(Stream source);

    /// <summary>
    /// Writes <paramref name="source"/> to <paramref name="destination"/> with all EXIF, IPTC and XMP removed.
    /// Both streams must be seekable; <paramref name="destination"/> must also be readable.
    /// </summary>
    void Strip(Stream source, Stream destination);
}
