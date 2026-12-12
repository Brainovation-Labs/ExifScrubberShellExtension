namespace ExifScrubber.Core.Formats.Jpeg;

internal static class JpegMarkers
{
    public const byte Prefix = 0xFF;
    public const byte StartOfImage = 0xD8;
    public const byte EndOfImage = 0xD9;
    public const byte StartOfScan = 0xDA;
    public const byte App1 = 0xE1;
    public const byte App13 = 0xED;
    private const byte Tem = 0x01;
    private const byte Restart0 = 0xD0;
    private const byte Restart7 = 0xD7;

    /// <summary>Markers that are not followed by a length field.</summary>
    public static bool IsStandalone(byte marker) =>
        marker is Tem or StartOfImage || (marker >= Restart0 && marker <= Restart7);
}
