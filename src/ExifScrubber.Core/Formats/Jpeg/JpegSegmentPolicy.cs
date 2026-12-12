using ExifScrubber.Core.Formats.Photoshop;

namespace ExifScrubber.Core.Formats.Jpeg;

internal enum SegmentAction
{
    Keep,
    Remove,
    Rewrite,
}

/// <summary>What to do with one JPEG segment, and the metadata it holds.</summary>
internal readonly record struct SegmentVerdict(SegmentAction Action, MetadataKinds Metadata, byte[]? Replacement = null)
{
    public static readonly SegmentVerdict Keep = new(SegmentAction.Keep, MetadataKinds.None);
}

/// <summary>Decides which APP segments carry EXIF, IPTC or XMP and how to remove it.</summary>
internal static class JpegSegmentPolicy
{
    private static ReadOnlySpan<byte> ExifId => "Exif\0"u8;
    private static ReadOnlySpan<byte> XmpId => "http://ns.adobe.com/xap/1.0/\0"u8;
    private static ReadOnlySpan<byte> ExtendedXmpId => "http://ns.adobe.com/xmp/extension/\0"u8;
    private static ReadOnlySpan<byte> PhotoshopId => "Photoshop 3.0\0"u8;

    /// <summary>Only APP1 and APP13 can hold the metadata this policy removes.</summary>
    public static bool IsCandidate(byte marker) => marker is JpegMarkers.App1 or JpegMarkers.App13;

    public static SegmentVerdict Evaluate(byte marker, byte[] payload)
    {
        ReadOnlySpan<byte> span = payload;
        return marker switch
        {
            JpegMarkers.App1 when span.StartsWith(ExifId) => new(SegmentAction.Remove, MetadataKinds.Exif),
            JpegMarkers.App1 when span.StartsWith(XmpId) || span.StartsWith(ExtendedXmpId) => new(SegmentAction.Remove, MetadataKinds.Xmp),
            JpegMarkers.App13 when span.StartsWith(PhotoshopId) => EvaluatePhotoshop(payload),
            _ => SegmentVerdict.Keep,
        };
    }

    private static SegmentVerdict EvaluatePhotoshop(byte[] payload)
    {
        int headerLength = PhotoshopId.Length;
        if (!PhotoshopResourceBlock.TryParse(payload.AsMemory(headerLength), out var block))
        {
            // Unreadable (or split across segments): drop it rather than risk leaving IPTC behind.
            return new(SegmentAction.Remove, MetadataKinds.Iptc);
        }

        MetadataKinds metadata = block.Metadata;
        if (metadata == MetadataKinds.None)
        {
            return SegmentVerdict.Keep;
        }

        byte[] remaining = block.WithoutMetadata();
        if (remaining.Length == 0)
        {
            return new(SegmentAction.Remove, metadata);
        }

        var replacement = new byte[headerLength + remaining.Length];
        PhotoshopId.CopyTo(replacement);
        remaining.CopyTo(replacement.AsSpan(headerLength));
        return new(SegmentAction.Rewrite, metadata, replacement);
    }
}
