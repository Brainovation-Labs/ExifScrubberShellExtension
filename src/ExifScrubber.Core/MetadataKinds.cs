namespace ExifScrubber.Core;

/// <summary>The families of embedded metadata this library can detect and remove.</summary>
[Flags]
public enum MetadataKinds
{
    None = 0,
    Exif = 1 << 0,
    Iptc = 1 << 1,
    Xmp = 1 << 2,
    All = Exif | Iptc | Xmp,
}

public static class MetadataKindsExtensions
{
    /// <summary>Formats the flags as a short human readable list, e.g. "EXIF, XMP".</summary>
    public static string ToDisplayString(this MetadataKinds kinds)
    {
        if (kinds == MetadataKinds.None)
        {
            return "none";
        }

        var parts = new List<string>(3);
        if (kinds.HasFlag(MetadataKinds.Exif)) parts.Add("EXIF");
        if (kinds.HasFlag(MetadataKinds.Iptc)) parts.Add("IPTC");
        if (kinds.HasFlag(MetadataKinds.Xmp)) parts.Add("XMP");
        return string.Join(", ", parts);
    }
}
