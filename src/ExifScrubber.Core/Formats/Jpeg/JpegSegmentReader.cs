using ExifScrubber.Core.IO;

namespace ExifScrubber.Core.Formats.Jpeg;

/// <summary>Sequential reader for the marker segments that precede a JPEG's first scan.</summary>
internal sealed class JpegSegmentReader
{
    private readonly Stream _stream;

    public JpegSegmentReader(Stream stream)
    {
        _stream = stream;
        if (stream.ReadByteOrThrow() != JpegMarkers.Prefix || stream.ReadByteOrThrow() != JpegMarkers.StartOfImage)
        {
            throw new InvalidDataException("Not a JPEG file.");
        }
    }

    public Stream BaseStream => _stream;

    /// <summary>Reads the next marker code, skipping fill bytes. Returns false at the end of the stream.</summary>
    public bool TryReadMarker(out byte marker)
    {
        marker = 0;
        int value = _stream.ReadByte();
        if (value < 0)
        {
            return false;
        }

        if (value != JpegMarkers.Prefix)
        {
            throw new InvalidDataException($"Expected a JPEG marker at offset {_stream.Position - 1}.");
        }

        do
        {
            value = _stream.ReadByteOrThrow();
        }
        while (value == JpegMarkers.Prefix);

        marker = (byte)value;
        return true;
    }

    /// <summary>Reads the 16-bit length that follows a marker and returns the payload length.</summary>
    public int ReadPayloadLength()
    {
        int length = _stream.ReadUInt16BigEndian();
        return length < 2 ? throw new InvalidDataException("Invalid JPEG segment length.") : length - 2;
    }

    public byte[] ReadPayload(int length)
    {
        var payload = new byte[length];
        _stream.ReadExactly(payload);
        return payload;
    }
}
