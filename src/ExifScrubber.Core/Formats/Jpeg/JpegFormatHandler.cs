using ExifScrubber.Core.IO;

namespace ExifScrubber.Core.Formats.Jpeg;

/// <summary>
/// JPEG/JFIF/EXIF handler. Removes the EXIF APP1 segment (including its thumbnail), XMP and
/// extended XMP APP1 segments, and the IPTC/EXIF/XMP resources of the Photoshop APP13 segment.
/// Everything from the first scan onwards is copied untouched, so the image is never re-encoded.
/// </summary>
public sealed class JpegFormatHandler : ImageFormatHandler
{
    public override string FormatName => "JPEG";

    public override int SignatureLength => 3;

    public override bool IsMatch(ReadOnlySpan<byte> header) =>
        header.Length >= 3 && header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF;

    protected override MetadataKinds DetectCore(Stream source)
    {
        var reader = new JpegSegmentReader(source);
        var found = MetadataKinds.None;

        while (reader.TryReadMarker(out byte marker) && marker is not (JpegMarkers.StartOfScan or JpegMarkers.EndOfImage))
        {
            if (JpegMarkers.IsStandalone(marker))
            {
                continue;
            }

            int length = reader.ReadPayloadLength();
            if (JpegSegmentPolicy.IsCandidate(marker))
            {
                found |= JpegSegmentPolicy.Evaluate(marker, reader.ReadPayload(length)).Metadata;
            }
            else
            {
                source.Skip(length);
            }
        }

        return found;
    }

    protected override void StripCore(Stream source, Stream destination)
    {
        var reader = new JpegSegmentReader(source);
        WriteMarker(destination, JpegMarkers.StartOfImage);

        while (reader.TryReadMarker(out byte marker))
        {
            if (marker is JpegMarkers.StartOfScan or JpegMarkers.EndOfImage)
            {
                // Entropy coded data and anything after it is copied verbatim.
                WriteMarker(destination, marker);
                source.CopyTo(destination);
                return;
            }

            if (JpegMarkers.IsStandalone(marker))
            {
                WriteMarker(destination, marker);
                continue;
            }

            int length = reader.ReadPayloadLength();
            if (!JpegSegmentPolicy.IsCandidate(marker))
            {
                WriteSegmentHeader(destination, marker, length);
                source.CopyBytes(destination, length);
                continue;
            }

            byte[] payload = reader.ReadPayload(length);
            SegmentVerdict verdict = JpegSegmentPolicy.Evaluate(marker, payload);
            switch (verdict.Action)
            {
                case SegmentAction.Keep:
                    WriteSegment(destination, marker, payload);
                    break;
                case SegmentAction.Rewrite:
                    WriteSegment(destination, marker, verdict.Replacement!);
                    break;
                case SegmentAction.Remove:
                    break;
            }
        }
    }

    private static void WriteMarker(Stream destination, byte marker)
    {
        destination.WriteByte(JpegMarkers.Prefix);
        destination.WriteByte(marker);
    }

    private static void WriteSegmentHeader(Stream destination, byte marker, int payloadLength)
    {
        WriteMarker(destination, marker);
        destination.WriteUInt16BigEndian(checked((ushort)(payloadLength + 2)));
    }

    private static void WriteSegment(Stream destination, byte marker, byte[] payload)
    {
        WriteSegmentHeader(destination, marker, payload.Length);
        destination.Write(payload);
    }
}
