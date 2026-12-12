using System.Buffers.Binary;

namespace ExifScrubber.Core.Formats.Photoshop;

/// <summary>
/// A parsed Photoshop "image resource block" (a list of 8BIM resources). JPEG APP13 segments and
/// the TIFF Photoshop tag store IPTC, EXIF and XMP copies here next to unrelated resources
/// (resolution, clipping paths, ...). This type removes only the metadata resources.
/// </summary>
internal sealed class PhotoshopResourceBlock
{
    private const ushort IptcNaa = 0x0404;
    private const ushort ExifData1 = 0x0422;
    private const ushort ExifData3 = 0x0423;
    private const ushort XmpMetadata = 0x0424;
    private const ushort IptcDigest = 0x0425;

    // "8BIM" plus the rarer signatures used by older or third-party writers.
    private static readonly uint[] KnownSignatures =
    [
        0x3842494D, // 8BIM
        0x4D655361, // MeSa
        0x50485554, // PHUT
        0x41674867, // AgHg
        0x44435352, // DCSR
    ];

    private readonly ReadOnlyMemory<byte> _data;
    private readonly List<Resource> _resources;

    private PhotoshopResourceBlock(ReadOnlyMemory<byte> data, List<Resource> resources)
    {
        _data = data;
        _resources = resources;
    }

    /// <summary>The metadata families present in the block.</summary>
    public MetadataKinds Metadata => _resources.Aggregate(MetadataKinds.None, (kinds, r) => kinds | Classify(r.Id));

    public int ResourceCount => _resources.Count;

    public IEnumerable<ushort> ResourceIds => _resources.Select(r => r.Id);

    public static bool TryParse(ReadOnlyMemory<byte> data, out PhotoshopResourceBlock block)
    {
        block = null!;
        var resources = new List<Resource>();
        ReadOnlySpan<byte> span = data.Span;
        int position = 0;

        while (position < span.Length)
        {
            ReadOnlySpan<byte> rest = span[position..];
            if (rest.Length < 12 || !KnownSignatures.Contains(BinaryPrimitives.ReadUInt32BigEndian(rest)))
            {
                // Writers sometimes pad the block with zeros; anything else is corrupt.
                if (rest.IndexOfAnyExcept((byte)0) >= 0)
                {
                    return false;
                }

                break;
            }

            ushort id = BinaryPrimitives.ReadUInt16BigEndian(rest[4..]);
            int nameField = (1 + rest[6] + 1) & ~1; // Pascal string padded to an even length.
            int sizeOffset = 6 + nameField;
            if (sizeOffset + 4 > rest.Length)
            {
                return false;
            }

            long size = BinaryPrimitives.ReadUInt32BigEndian(rest[sizeOffset..]);
            long end = sizeOffset + 4L + size;
            if (end > rest.Length)
            {
                return false;
            }

            end = Math.Min(end + (size & 1), rest.Length); // Data is padded to even; tolerate a missing final pad.
            resources.Add(new Resource(id, position, (int)end));
            position += (int)end;
        }

        block = new PhotoshopResourceBlock(data, resources);
        return true;
    }

    /// <summary>Serializes the block without its IPTC, EXIF and XMP resources.</summary>
    public byte[] WithoutMetadata()
    {
        var kept = _resources.Where(r => Classify(r.Id) == MetadataKinds.None).ToList();
        var output = new byte[kept.Sum(r => r.Length)];
        int position = 0;
        foreach (var resource in kept)
        {
            _data.Span.Slice(resource.Offset, resource.Length).CopyTo(output.AsSpan(position));
            position += resource.Length;
        }

        return output;
    }

    private static MetadataKinds Classify(ushort id) => id switch
    {
        IptcNaa or IptcDigest => MetadataKinds.Iptc,
        ExifData1 or ExifData3 => MetadataKinds.Exif,
        XmpMetadata => MetadataKinds.Xmp,
        _ => MetadataKinds.None,
    };

    private readonly record struct Resource(ushort Id, int Offset, int Length);
}
