namespace ExifScrubber.Core.Formats.Tiff;

/// <summary>
/// Classic TIFF handler. Removes the EXIF, GPS and Interoperability sub-IFDs, the IPTC and XMP
/// tags, IPTC/EXIF/XMP Photoshop resources and descriptive EXIF tags (camera make, artist, dates...).
/// Image data is never moved; freed bytes are zeroed. BigTIFF is not supported.
/// </summary>
public sealed class TiffFormatHandler : ImageFormatHandler
{
    public override string FormatName => "TIFF";

    public override int SignatureLength => 4;

    public override bool IsMatch(ReadOnlySpan<byte> header) =>
        header.StartsWith("II*\0"u8) || header.StartsWith("MM\0*"u8);

    protected override MetadataKinds DetectCore(Stream source) =>
        new TiffMetadataScrubber(TiffDocument.Open(source)).Detect();

    protected override void StripCore(Stream source, Stream destination)
    {
        source.CopyTo(destination);
        new TiffMetadataScrubber(TiffDocument.Open(destination)).Scrub();
    }
}
