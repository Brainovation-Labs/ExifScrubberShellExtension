namespace ExifScrubber.Core.Formats.Tiff;

/// <summary>One 12-byte IFD entry of a classic TIFF file.</summary>
internal readonly record struct TiffEntry(ushort Tag, ushort Type, uint Count, uint ValueField, long Position)
{
    public const int Size = 12;

    /// <summary>Size in bytes of the entry's value; 0 for unknown types.</summary>
    public long DataLength => TypeSize(Type) * (long)Count;

    /// <summary>Values of 4 bytes or less are stored in the entry itself.</summary>
    public bool IsInline => DataLength <= 4;

    public long DataOffset => IsInline ? Position + 8 : ValueField;

    private static int TypeSize(ushort type) => type switch
    {
        1 or 2 or 6 or 7 => 1,  // BYTE, ASCII, SBYTE, UNDEFINED
        3 or 8 => 2,            // SHORT, SSHORT
        4 or 9 or 11 or 13 => 4, // LONG, SLONG, FLOAT, IFD
        5 or 10 or 12 => 8,     // RATIONAL, SRATIONAL, DOUBLE
        _ => 0,
    };
}

/// <summary>An image file directory: its entries and the offset of the next IFD.</summary>
internal sealed record TiffIfd(long Position, IReadOnlyList<TiffEntry> Entries, uint NextIfdOffset)
{
    public long Length => 2 + (Entries.Count * (long)TiffEntry.Size) + 4;
}
