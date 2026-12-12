using System.Buffers.Binary;
using System.Text;
using ExifScrubber.Core.IO;

namespace ExifScrubber.Core.Formats.Png;

/// <summary>
/// PNG handler. Removes eXIf chunks, the XMP iTXt chunk and "Raw profile" text chunks carrying
/// EXIF, IPTC or XMP. Chunks are dropped whole, so the CRCs of the remaining chunks stay valid.
/// </summary>
public sealed class PngFormatHandler : ImageFormatHandler
{
    private static ReadOnlySpan<byte> Signature => [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    private const int CrcLength = 4;

    public override string FormatName => "PNG";

    public override int SignatureLength => 8;

    public override bool IsMatch(ReadOnlySpan<byte> header) => header.StartsWith(Signature);

    protected override MetadataKinds DetectCore(Stream source)
    {
        ReadSignature(source);
        var found = MetadataKinds.None;

        while (TryReadChunkHeader(source, out var header))
        {
            MetadataKinds kinds = PngChunkPolicy.ClassifyByType(header.Type);
            long remaining = header.Length + CrcLength;
            if (PngChunkPolicy.IsTextChunk(header.Type))
            {
                byte[] prefix = ReadKeywordPrefix(source, header.Length);
                kinds = PngChunkPolicy.ClassifyTextKeyword(prefix);
                remaining -= prefix.Length;
            }

            found |= kinds;
            source.Skip(remaining);
            if (header.Type == "IEND")
            {
                break;
            }
        }

        return found;
    }

    protected override void StripCore(Stream source, Stream destination)
    {
        ReadSignature(source);
        destination.Write(Signature);

        while (TryReadChunkHeader(source, out var header))
        {
            long remaining = header.Length + CrcLength;
            byte[] prefix = [];
            MetadataKinds kinds = PngChunkPolicy.ClassifyByType(header.Type);
            if (PngChunkPolicy.IsTextChunk(header.Type))
            {
                prefix = ReadKeywordPrefix(source, header.Length);
                kinds = PngChunkPolicy.ClassifyTextKeyword(prefix);
                remaining -= prefix.Length;
            }

            if (kinds != MetadataKinds.None)
            {
                source.Skip(remaining);
                continue;
            }

            destination.Write(header.RawBytes);
            destination.Write(prefix);
            source.CopyBytes(destination, remaining);

            if (header.Type == "IEND")
            {
                source.CopyTo(destination); // Preserve any trailing bytes verbatim.
                return;
            }
        }
    }

    private static void ReadSignature(Stream source)
    {
        Span<byte> signature = stackalloc byte[8];
        source.ReadExactly(signature);
        if (!signature.SequenceEqual(Signature))
        {
            throw new InvalidDataException("Not a PNG file.");
        }
    }

    private static bool TryReadChunkHeader(Stream source, out ChunkHeader header)
    {
        var raw = new byte[8];
        if (!source.TryReadExactly(raw))
        {
            header = default;
            return false;
        }

        uint length = BinaryPrimitives.ReadUInt32BigEndian(raw);
        if (length > int.MaxValue)
        {
            throw new InvalidDataException("Invalid PNG chunk length.");
        }

        header = new ChunkHeader(length, Encoding.ASCII.GetString(raw, 4, 4), raw);
        return true;
    }

    private static byte[] ReadKeywordPrefix(Stream source, uint chunkLength)
    {
        var prefix = new byte[Math.Min(chunkLength, PngChunkPolicy.KeywordPrefixLength)];
        source.ReadExactly(prefix);
        return prefix;
    }

    private readonly record struct ChunkHeader(uint Length, string Type, byte[] RawBytes);
}
