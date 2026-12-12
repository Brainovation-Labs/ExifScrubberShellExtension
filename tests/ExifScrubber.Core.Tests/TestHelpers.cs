using ExifScrubber.Core.Formats;

namespace ExifScrubber.Core.Tests;

internal static class TestHelpers
{
    public static MetadataKinds Detect(IImageFormatHandler handler, byte[] image) => handler.Detect(new MemoryStream(image));

    public static byte[] Strip(IImageFormatHandler handler, byte[] image)
    {
        var output = new MemoryStream();
        handler.Strip(new MemoryStream(image), output);
        return output.ToArray();
    }
}
