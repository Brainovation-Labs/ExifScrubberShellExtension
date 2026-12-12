using System.Buffers.Binary;

namespace ExifScrubber.Core.Formats.Tiff;

/// <summary>
/// Random access view of a classic (32-bit offset) TIFF stream that handles the file's byte order.
/// </summary>
internal sealed class TiffDocument
{
    private const int MaxEntriesPerIfd = 4096;
    private const int MaxIfdChainLength = 1024;

    private readonly Stream _stream;
    private readonly bool _littleEndian;

    private TiffDocument(Stream stream, bool littleEndian, uint firstIfdOffset)
    {
        _stream = stream;
        _littleEndian = littleEndian;
        FirstIfdOffset = firstIfdOffset;
    }

    public uint FirstIfdOffset { get; }

    public long Length => _stream.Length;

    public static TiffDocument Open(Stream stream)
    {
        Span<byte> header = stackalloc byte[8];
        stream.Position = 0;
        stream.ReadExactly(header);

        bool littleEndian = header[0] == (byte)'I' && header[1] == (byte)'I';
        bool bigEndian = header[0] == (byte)'M' && header[1] == (byte)'M';
        if (!littleEndian && !bigEndian)
        {
            throw new InvalidDataException("Not a TIFF file.");
        }

        ushort magic = littleEndian ? BinaryPrimitives.ReadUInt16LittleEndian(header[2..]) : BinaryPrimitives.ReadUInt16BigEndian(header[2..]);
        if (magic != 42)
        {
            throw new InvalidDataException("Only classic TIFF files are supported.");
        }

        uint first = littleEndian ? BinaryPrimitives.ReadUInt32LittleEndian(header[4..]) : BinaryPrimitives.ReadUInt32BigEndian(header[4..]);
        return new TiffDocument(stream, littleEndian, first);
    }

    /// <summary>True when an IFD could start at <paramref name="offset"/>.</summary>
    public bool IsValidIfdOffset(long offset) => offset >= 8 && offset + 2 <= Length;

    /// <summary>True when the byte range lies inside the file, after the header.</summary>
    public bool IsValidRange(long offset, long length) => offset >= 8 && length >= 0 && offset + length <= Length;

    /// <summary>Enumerates the main IFD chain (one IFD per page or subfile), guarding against loops.</summary>
    public IReadOnlyList<TiffIfd> ReadIfdChain()
    {
        var chain = new List<TiffIfd>();
        var visited = new HashSet<long>();
        long offset = FirstIfdOffset;
        while (offset != 0 && chain.Count < MaxIfdChainLength && IsValidIfdOffset(offset) && visited.Add(offset))
        {
            TiffIfd ifd = ReadIfd(offset);
            chain.Add(ifd);
            offset = ifd.NextIfdOffset;
        }

        return chain;
    }

    public TiffIfd ReadIfd(long offset)
    {
        int count = ReadUInt16(offset);
        if (count > MaxEntriesPerIfd || !IsValidRange(offset, 2 + (count * (long)TiffEntry.Size)))
        {
            throw new InvalidDataException($"Invalid TIFF directory at offset {offset}.");
        }

        byte[] raw = ReadBytes(offset + 2, count * TiffEntry.Size);
        var entries = new TiffEntry[count];
        for (int i = 0; i < count; i++)
        {
            ReadOnlySpan<byte> e = raw.AsSpan(i * TiffEntry.Size, TiffEntry.Size);
            entries[i] = new TiffEntry(UInt16(e), UInt16(e[2..]), UInt32(e[4..]), UInt32(e[8..]), offset + 2 + (i * TiffEntry.Size));
        }

        long nextPosition = offset + 2 + (count * (long)TiffEntry.Size);
        uint next = nextPosition + 4 <= Length ? ReadUInt32(nextPosition) : 0;
        return new TiffIfd(offset, entries, next);
    }

    public byte[] ReadBytes(long offset, int length)
    {
        var buffer = new byte[length];
        _stream.Position = offset;
        _stream.ReadExactly(buffer);
        return buffer;
    }

    public void WriteBytes(long offset, ReadOnlySpan<byte> data)
    {
        _stream.Position = offset;
        _stream.Write(data);
    }

    /// <summary>Overwrites a range with zeros; ranges outside the file are ignored.</summary>
    public void Zero(long offset, long length)
    {
        if (length <= 0 || !IsValidRange(offset, length))
        {
            return;
        }

        Span<byte> zeros = stackalloc byte[4096];
        zeros.Clear();
        _stream.Position = offset;
        while (length > 0)
        {
            int chunk = (int)Math.Min(zeros.Length, length);
            _stream.Write(zeros[..chunk]);
            length -= chunk;
        }
    }

    public ushort ReadUInt16(long offset) => UInt16(ReadBytes(offset, 2));

    public uint ReadUInt32(long offset) => UInt32(ReadBytes(offset, 4));

    public void WriteUInt16(long offset, ushort value)
    {
        Span<byte> buffer = stackalloc byte[2];
        if (_littleEndian) BinaryPrimitives.WriteUInt16LittleEndian(buffer, value);
        else BinaryPrimitives.WriteUInt16BigEndian(buffer, value);
        WriteBytes(offset, buffer);
    }

    public void WriteUInt32(long offset, uint value)
    {
        Span<byte> buffer = stackalloc byte[4];
        if (_littleEndian) BinaryPrimitives.WriteUInt32LittleEndian(buffer, value);
        else BinaryPrimitives.WriteUInt32BigEndian(buffer, value);
        WriteBytes(offset, buffer);
    }

    /// <summary>Updates the count field (bytes 4-7) of a raw 12-byte entry in the file's byte order.</summary>
    public void EncodeEntryCount(Span<byte> rawEntry, uint count)
    {
        if (_littleEndian) BinaryPrimitives.WriteUInt32LittleEndian(rawEntry[4..], count);
        else BinaryPrimitives.WriteUInt32BigEndian(rawEntry[4..], count);
    }

    private ushort UInt16(ReadOnlySpan<byte> data) =>
        _littleEndian ? BinaryPrimitives.ReadUInt16LittleEndian(data) : BinaryPrimitives.ReadUInt16BigEndian(data);

    private uint UInt32(ReadOnlySpan<byte> data) =>
        _littleEndian ? BinaryPrimitives.ReadUInt32LittleEndian(data) : BinaryPrimitives.ReadUInt32BigEndian(data);
}
