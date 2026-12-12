namespace ExifScrubber.Core.Formats.Tiff;

/// <summary>TIFF tags that hold, or point to, EXIF, IPTC or XMP metadata.</summary>
internal static class TiffTags
{
    public const ushort Xmp = 700;
    public const ushort IptcNaa = 33723;
    public const ushort Photoshop = 34377;
    public const ushort ExifIfd = 34665;
    public const ushort GpsIfd = 34853;
    public const ushort InteropIfd = 40965;
    public const ushort TypeIfd = 13;

    /// <summary>Descriptive EXIF/TIFF tags stored directly in the image IFDs.</summary>
    private static readonly HashSet<ushort> DescriptiveExifTags =
    [
        270,   // ImageDescription
        271,   // Make
        272,   // Model
        305,   // Software
        306,   // DateTime
        315,   // Artist
        316,   // HostComputer
        18246, // Rating
        18249, // RatingPercent
        33432, // Copyright
        40091, // XPTitle
        40092, // XPComment
        40093, // XPAuthor
        40094, // XPKeywords
        40095, // XPSubject
        50341, // PrintIM
    ];

    /// <summary>Tags whose value is the offset of a sub-IFD that must be erased with them.</summary>
    public static bool IsSubIfdPointer(in TiffEntry entry) =>
        entry.Tag is ExifIfd or GpsIfd or InteropIfd || entry.Type == TypeIfd;

    /// <summary>Metadata a tag holds; the Photoshop tag is classified from its contents instead.</summary>
    public static MetadataKinds Classify(ushort tag) => tag switch
    {
        ExifIfd or GpsIfd or InteropIfd => MetadataKinds.Exif,
        IptcNaa => MetadataKinds.Iptc,
        Xmp => MetadataKinds.Xmp,
        _ when DescriptiveExifTags.Contains(tag) => MetadataKinds.Exif,
        _ => MetadataKinds.None,
    };
}
