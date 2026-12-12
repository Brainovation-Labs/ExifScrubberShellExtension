using System.Buffers.Binary;
using System.Text;

namespace ExifScrubber.Core.Tests;

/// <summary>Builds small synthetic images with known metadata layouts.</summary>
internal static class ImageBuilders
{
    public static readonly byte[] ScanData = [0x12, 0x34, 0xFF, 0x00, 0x56, 0xFF, 0xD9];

    public static byte[] PhotoshopResource(ushort id, byte[] data)
    {
        var ms = new MemoryStream();
        ms.Write("8BIM"u8);
        WriteBE16(ms, id);
        ms.Write([0, 0]); // empty Pascal name, padded
        WriteBE32(ms, (uint)data.Length);
        ms.Write(data);
        if (data.Length % 2 == 1) ms.WriteByte(0);
        return ms.ToArray();
    }

    public static byte[] Jpeg(bool exif = true, bool xmp = true, bool iptc = true)
    {
        var ms = new MemoryStream();
        ms.Write([0xFF, 0xD8]);
        Segment(ms, 0xE0, [.. "JFIF\0"u8, 1, 1, 0, 0, 1, 0, 1, 0, 0]);
        if (exif) Segment(ms, 0xE1, [.. "Exif\0\0"u8, .. "II*\0SECRET-CAMERA"u8]);
        if (xmp) Segment(ms, 0xE1, [.. "http://ns.adobe.com/xap/1.0/\0"u8, .. "<x:xmpmeta>SECRET-XMP</x:xmpmeta>"u8]);
        Segment(ms, 0xE2, [.. "ICC_PROFILE\0"u8, 1, 1, 9, 9]);
        if (iptc)
        {
            Segment(ms, 0xED,
            [
                .. "Photoshop 3.0\0"u8,
                .. PhotoshopResource(0x03ED, [0, 72, 0, 0, 0, 1]),
                .. PhotoshopResource(0x0404, [.. "SECRET-IPTC"u8]),
            ]);
        }

        Segment(ms, 0xDB, [0, 1, 2, 3]);
        ms.Write([0xFF, 0xDA]);
        ms.Write(ScanData);
        return ms.ToArray();
    }

    public static byte[] Png()
    {
        var ms = new MemoryStream();
        ms.Write([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);
        Chunk(ms, "IHDR", new byte[13]);
        Chunk(ms, "eXIf", [.. "MM\0*SECRET-EXIF"u8]);
        Chunk(ms, "iTXt", [.. "XML:com.adobe.xmp\0\0\0\0\0"u8, .. "SECRET-XMP"u8]);
        Chunk(ms, "tEXt", [.. "Raw profile type iptc\0"u8, .. "SECRET-IPTC"u8]);
        Chunk(ms, "tEXt", [.. "Comment\0"u8, .. "keep me"u8]);
        Chunk(ms, "IDAT", [1, 2, 3, 4]);
        Chunk(ms, "IEND", []);
        return ms.ToArray();
    }

    public static byte[] WebP()
    {
        var chunks = new MemoryStream();
        RiffChunk(chunks, "VP8X", [0x0C, 0, 0, 0, 9, 0, 0, 9, 0, 0]);
        RiffChunk(chunks, "VP8 ", [1, 2, 3, 4, 5]); // odd length, padded
        RiffChunk(chunks, "EXIF", [.. "II*\0SECRET-EXIF"u8]);
        RiffChunk(chunks, "XMP ", [.. "SECRET-XMP"u8]);

        var ms = new MemoryStream();
        ms.Write("RIFF"u8);
        WriteLE32(ms, (uint)(4 + chunks.Length));
        ms.Write("WEBP"u8);
        chunks.WriteTo(ms);
        return ms.ToArray();
    }

    /// <summary>
    /// Little-endian TIFF: IFD0 = width, height, ImageDescription, StripOffsets, XMP, IPTC, Exif IFD pointer;
    /// Exif IFD = DateTimeOriginal.
    /// </summary>
    public static byte[] Tiff(bool bigEndian = false)
    {
        var data = new byte[512];
        var w = new TiffWriter(data, bigEndian);
        data[0] = data[1] = (byte)(bigEndian ? 'M' : 'I');
        w.U16(2, 42);
        w.U32(4, 8);

        byte[] description = Encoding.ASCII.GetBytes("SECRET-DESCRIPTION\0");
        byte[] xmp = Encoding.ASCII.GetBytes("SECRET-XMP-PACKET");
        byte[] iptc = Encoding.ASCII.GetBytes("SECRET-IPTC-DATA");
        byte[] date = Encoding.ASCII.GetBytes("2001:02:03 04:05:06\0");

        const int descOffset = 200, xmpOffset = 240, iptcOffset = 280, exifIfd = 320, dateOffset = 360, pixels = 400;
        description.CopyTo(data, descOffset);
        xmp.CopyTo(data, xmpOffset);
        iptc.CopyTo(data, iptcOffset);
        date.CopyTo(data, dateOffset);
        data[pixels] = 0xAB;

        (ushort Tag, ushort Type, uint Count, uint Value)[] ifd0 =
        [
            (256, 3, 1, 1),
            (257, 3, 1, 1),
            (270, 2, (uint)description.Length, descOffset),
            (273, 4, 1, pixels),
            (700, 1, (uint)xmp.Length, xmpOffset),
            (33723, 7, (uint)iptc.Length, iptcOffset),
            (34665, 4, 1, exifIfd),
        ];
        w.Ifd(8, ifd0, next: 0);
        w.Ifd(exifIfd, [(36867, 2, (uint)date.Length, dateOffset)], next: 0);
        return data;
    }

    public static bool Contains(byte[] haystack, string text) =>
        haystack.AsSpan().IndexOf(Encoding.ASCII.GetBytes(text)) >= 0;

    private static void Segment(Stream s, byte marker, byte[] payload)
    {
        s.WriteByte(0xFF);
        s.WriteByte(marker);
        WriteBE16(s, (ushort)(payload.Length + 2));
        s.Write(payload);
    }

    private static void Chunk(Stream s, string type, byte[] data)
    {
        WriteBE32(s, (uint)data.Length);
        s.Write(Encoding.ASCII.GetBytes(type));
        s.Write(data);
        WriteBE32(s, 0xDEADBEEF); // CRC is not validated by the handler
    }

    private static void RiffChunk(Stream s, string fourCC, byte[] data)
    {
        s.Write(Encoding.ASCII.GetBytes(fourCC));
        WriteLE32(s, (uint)data.Length);
        s.Write(data);
        if (data.Length % 2 == 1) s.WriteByte(0);
    }

    private static void WriteBE16(Stream s, ushort v) { Span<byte> b = stackalloc byte[2]; BinaryPrimitives.WriteUInt16BigEndian(b, v); s.Write(b); }
    private static void WriteBE32(Stream s, uint v) { Span<byte> b = stackalloc byte[4]; BinaryPrimitives.WriteUInt32BigEndian(b, v); s.Write(b); }
    private static void WriteLE32(Stream s, uint v) { Span<byte> b = stackalloc byte[4]; BinaryPrimitives.WriteUInt32LittleEndian(b, v); s.Write(b); }

    private sealed class TiffWriter(byte[] data, bool bigEndian)
    {
        public void U16(int at, ushort v)
        {
            if (bigEndian) BinaryPrimitives.WriteUInt16BigEndian(data.AsSpan(at), v);
            else BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(at), v);
        }

        public void U32(int at, uint v)
        {
            if (bigEndian) BinaryPrimitives.WriteUInt32BigEndian(data.AsSpan(at), v);
            else BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(at), v);
        }

        public void Ifd(int at, (ushort Tag, ushort Type, uint Count, uint Value)[] entries, uint next)
        {
            U16(at, (ushort)entries.Length);
            for (int i = 0; i < entries.Length; i++)
            {
                int e = at + 2 + (i * 12);
                U16(e, entries[i].Tag);
                U16(e + 2, entries[i].Type);
                U32(e + 4, entries[i].Count);
                if (entries[i].Type == 3 && entries[i].Count == 1) U16(e + 8, (ushort)entries[i].Value);
                else U32(e + 8, entries[i].Value);
            }

            U32(at + 2 + (entries.Length * 12), next);
        }
    }
}
