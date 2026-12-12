using System.Buffers;
using System.Buffers.Binary;

namespace ExifScrubber.Core.IO;

/// <summary>Low level helpers shared by the format parsers.</summary>
internal static class StreamExtensions
{
    private const int CopyBufferSize = 81920;

    /// <summary>Copies exactly <paramref name="count"/> bytes, failing on a truncated source.</summary>
    public static void CopyBytes(this Stream source, Stream destination, long count)
    {
        if (count <= 0)
        {
            return;
        }

        byte[] buffer = ArrayPool<byte>.Shared.Rent((int)Math.Min(CopyBufferSize, count));
        try
        {
            while (count > 0)
            {
                int read = source.Read(buffer, 0, (int)Math.Min(buffer.Length, count));
                if (read == 0)
                {
                    throw new EndOfStreamException("The image ended unexpectedly.");
                }

                destination.Write(buffer, 0, read);
                count -= read;
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    /// <summary>Advances the position by <paramref name="count"/> bytes, failing if that passes the end.</summary>
    public static void Skip(this Stream stream, long count)
    {
        if (count < 0 || stream.Position + count > stream.Length)
        {
            throw new EndOfStreamException("The image ended unexpectedly.");
        }

        stream.Seek(count, SeekOrigin.Current);
    }

    /// <summary>
    /// Fills <paramref name="buffer"/>. Returns false on a clean end of stream (no bytes available)
    /// and throws when the stream ends part way through.
    /// </summary>
    public static bool TryReadExactly(this Stream stream, Span<byte> buffer)
    {
        int read = stream.ReadAtLeast(buffer, buffer.Length, throwOnEndOfStream: false);
        if (read == 0)
        {
            return false;
        }

        if (read < buffer.Length)
        {
            throw new EndOfStreamException("The image ended unexpectedly.");
        }

        return true;
    }

    public static byte ReadByteOrThrow(this Stream stream)
    {
        int value = stream.ReadByte();
        return value < 0 ? throw new EndOfStreamException("The image ended unexpectedly.") : (byte)value;
    }

    public static ushort ReadUInt16BigEndian(this Stream stream)
    {
        Span<byte> buffer = stackalloc byte[2];
        stream.ReadExactly(buffer);
        return BinaryPrimitives.ReadUInt16BigEndian(buffer);
    }

    public static void WriteUInt16BigEndian(this Stream stream, ushort value)
    {
        Span<byte> buffer = stackalloc byte[2];
        BinaryPrimitives.WriteUInt16BigEndian(buffer, value);
        stream.Write(buffer);
    }

    public static void WriteUInt32LittleEndian(this Stream stream, uint value)
    {
        Span<byte> buffer = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32LittleEndian(buffer, value);
        stream.Write(buffer);
    }
}
