using System.Buffers.Binary;
using System.Text;
using ExifScrubber.Core.IO;

namespace ExifScrubber.Core.Formats.WebP;

/// <summary>
/// WebP (RIFF) handler. Removes the EXIF and "XMP " chunks, clears the matching VP8X flags and
/// rewrites the RIFF size.
/// </summary>
public sealed class WebPFormatHandler : ImageFormatHandler
{
    private const int RiffHeaderLength = 12;
    private const int ChunkHeaderLength = 8;
    private const byte VP8XExifFlag = 0x08;
    private const byte VP8XXmpFlag = 0x04;

    public override string FormatName => "WebP";

    public override int SignatureLength => 12;

    public override bool IsMatch(ReadOnlySpan<byte> header) =>
        header.Length >= 12 && header[..4].SequenceEqual("RIFF"u8) && header[8..12].SequenceEqual("WEBP"u8);

    protected override MetadataKinds DetectCore(Stream source) =>
        ReadChunks(source, out _).Aggregate(MetadataKinds.None, (kinds, chunk) => kinds | Classify(chunk.FourCC));

    protected override void StripCore(Stream source, Stream destination)
    {
        List<Chunk> chunks = ReadChunks(source, out long riffEnd);
        List<Chunk> kept = chunks.Where(c => Classify(c.FourCC) == MetadataKinds.None).ToList();

        long riffSize = 4 + kept.Sum(c => c.TotalLength);
        if (riffSize > uint.MaxValue)
        {
            throw new InvalidDataException("WebP file is too large.");
        }

        destination.Write("RIFF"u8);
        destination.WriteUInt32LittleEndian((uint)riffSize);
        destination.Write("WEBP"u8);

        foreach (var chunk in kept)
        {
            source.Position = chunk.Offset;
            if (chunk.FourCC == "VP8X" && chunk.DataLength > 0)
            {
                var bytes = new byte[chunk.TotalLength];
                source.ReadExactly(bytes);
                bytes[ChunkHeaderLength] &= unchecked((byte)~(VP8XExifFlag | VP8XXmpFlag));
                destination.Write(bytes);
            }
            else
            {
                source.CopyBytes(destination, chunk.TotalLength);
            }
        }

        if (riffEnd < source.Length)
        {
            source.Position = riffEnd;
            source.CopyTo(destination); // Preserve any trailing bytes verbatim.
        }
    }

    private static MetadataKinds Classify(string fourCC) => fourCC switch
    {
        "EXIF" => MetadataKinds.Exif,
        "XMP " => MetadataKinds.Xmp,
        _ => MetadataKinds.None,
    };

    private static List<Chunk> ReadChunks(Stream source, out long riffEnd)
    {
        Span<byte> header = stackalloc byte[RiffHeaderLength];
        source.ReadExactly(header);
        if (!header[..4].SequenceEqual("RIFF"u8) || !header[8..].SequenceEqual("WEBP"u8))
        {
            throw new InvalidDataException("Not a WebP file.");
        }

        riffEnd = Math.Min(8L + BinaryPrimitives.ReadUInt32LittleEndian(header[4..]), source.Length);
        var chunks = new List<Chunk>();
        long position = RiffHeaderLength;
        Span<byte> chunkHeader = stackalloc byte[ChunkHeaderLength];

        while (position + ChunkHeaderLength <= riffEnd)
        {
            source.Position = position;
            source.ReadExactly(chunkHeader);
            uint dataLength = BinaryPrimitives.ReadUInt32LittleEndian(chunkHeader[4..]);
            long dataEnd = position + ChunkHeaderLength + dataLength;
            if (dataEnd > riffEnd)
            {
                throw new InvalidDataException("WebP chunk extends past the end of the file.");
            }

            long padded = Math.Min(dataEnd + (dataLength & 1), riffEnd);
            chunks.Add(new Chunk(Encoding.ASCII.GetString(chunkHeader[..4]), position, dataLength, padded - position));
            position = padded;
        }

        return chunks;
    }

    private readonly record struct Chunk(string FourCC, long Offset, uint DataLength, long TotalLength);
}
