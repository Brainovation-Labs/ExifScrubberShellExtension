using System.Text;

namespace ExifScrubber.Core.Formats.Png;

/// <summary>Decides which PNG chunks hold EXIF, IPTC or XMP.</summary>
internal static class PngChunkPolicy
{
    /// <summary>Longest keyword (79) plus its terminator.</summary>
    public const int KeywordPrefixLength = 80;

    private const string XmpKeyword = "XML:com.adobe.xmp";
    private const string RawProfilePrefix = "Raw profile type ";

    /// <summary>Metadata held by a chunk that can be decided from its type alone.</summary>
    public static MetadataKinds ClassifyByType(string type) => type switch
    {
        "eXIf" or "zxIf" => MetadataKinds.Exif,
        _ => MetadataKinds.None,
    };

    /// <summary>Text chunks need their keyword inspected.</summary>
    public static bool IsTextChunk(string type) => type is "tEXt" or "zTXt" or "iTXt";

    /// <summary>Classifies a text chunk from the first bytes of its data (the keyword).</summary>
    public static MetadataKinds ClassifyTextKeyword(ReadOnlySpan<byte> prefix)
    {
        int terminator = prefix.IndexOf((byte)0);
        if (terminator <= 0)
        {
            return MetadataKinds.None;
        }

        string keyword = Encoding.Latin1.GetString(prefix[..terminator]);
        if (keyword == XmpKeyword)
        {
            return MetadataKinds.Xmp;
        }

        // ImageMagick / ExifTool "Raw profile type xxx" chunks.
        if (!keyword.StartsWith(RawProfilePrefix, StringComparison.OrdinalIgnoreCase))
        {
            return MetadataKinds.None;
        }

        return keyword[RawProfilePrefix.Length..].ToUpperInvariant() switch
        {
            "EXIF" or "APP1" => MetadataKinds.Exif,
            "IPTC" or "8BIM" => MetadataKinds.Iptc,
            "XMP" => MetadataKinds.Xmp,
            _ => MetadataKinds.None,
        };
    }
}
