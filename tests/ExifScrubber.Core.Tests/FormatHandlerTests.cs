using System.Buffers.Binary;
using ExifScrubber.Core.Formats;
using ExifScrubber.Core.Formats.Jpeg;
using ExifScrubber.Core.Formats.Png;
using ExifScrubber.Core.Formats.Photoshop;
using ExifScrubber.Core.Formats.Tiff;
using ExifScrubber.Core.Formats.WebP;
using static ExifScrubber.Core.Tests.ImageBuilders;
using static ExifScrubber.Core.Tests.TestHelpers;

namespace ExifScrubber.Core.Tests;

public class JpegFormatHandlerTests
{
    private readonly JpegFormatHandler _handler = new();

    [Fact]
    public void Detect_reports_every_kind() =>
        Assert.Equal(MetadataKinds.All, Detect(_handler, Jpeg()));

    [Fact]
    public void Detect_reports_none_for_clean_file() =>
        Assert.Equal(MetadataKinds.None, Detect(_handler, Jpeg(exif: false, xmp: false, iptc: false)));

    [Fact]
    public void Strip_removes_metadata_and_keeps_everything_else()
    {
        byte[] stripped = Strip(_handler, Jpeg());

        Assert.Equal(MetadataKinds.None, Detect(_handler, stripped));
        Assert.False(Contains(stripped, "SECRET"));
        Assert.True(Contains(stripped, "JFIF"));
        Assert.True(Contains(stripped, "ICC_PROFILE"));
        Assert.True(Contains(stripped, "Photoshop 3.0")); // non-metadata resource 0x03ED kept
        Assert.Equal(ScanData, stripped[^ScanData.Length..]);
    }

    [Fact]
    public void Strip_of_clean_file_is_identity()
    {
        byte[] clean = Jpeg(exif: false, xmp: false, iptc: false);
        Assert.Equal(clean, Strip(_handler, clean));
    }
}

public class PngFormatHandlerTests
{
    private readonly PngFormatHandler _handler = new();

    [Fact]
    public void Detect_reports_every_kind() => Assert.Equal(MetadataKinds.All, Detect(_handler, Png()));

    [Fact]
    public void Strip_removes_metadata_chunks_only()
    {
        byte[] stripped = Strip(_handler, Png());

        Assert.Equal(MetadataKinds.None, Detect(_handler, stripped));
        Assert.False(Contains(stripped, "SECRET"));
        Assert.True(Contains(stripped, "keep me"));
        Assert.True(Contains(stripped, "IDAT"));
        Assert.True(Contains(stripped, "IEND"));
    }
}

public class WebPFormatHandlerTests
{
    private readonly WebPFormatHandler _handler = new();

    [Fact]
    public void Detect_reports_exif_and_xmp() => Assert.Equal(MetadataKinds.Exif | MetadataKinds.Xmp, Detect(_handler, WebP()));

    [Fact]
    public void Strip_removes_chunks_clears_flags_and_fixes_size()
    {
        byte[] stripped = Strip(_handler, WebP());

        Assert.Equal(MetadataKinds.None, Detect(_handler, stripped));
        Assert.False(Contains(stripped, "SECRET"));
        Assert.Equal((uint)(stripped.Length - 8), BinaryPrimitives.ReadUInt32LittleEndian(stripped.AsSpan(4)));
        Assert.Equal(0, stripped[20] & 0x0C); // VP8X flags byte
        Assert.True(Contains(stripped, "VP8 "));
    }
}

public class TiffFormatHandlerTests
{
    private readonly TiffFormatHandler _handler = new();

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Detect_reports_every_kind(bool bigEndian) =>
        Assert.Equal(MetadataKinds.All, Detect(_handler, Tiff(bigEndian)));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Strip_removes_tags_zeroes_values_and_keeps_image(bool bigEndian)
    {
        byte[] original = Tiff(bigEndian);
        byte[] stripped = Strip(_handler, original);

        Assert.Equal(original.Length, stripped.Length);
        Assert.Equal(MetadataKinds.None, Detect(_handler, stripped));
        Assert.False(Contains(stripped, "SECRET"));
        Assert.False(Contains(stripped, "2001:02:03"));
        Assert.Equal(0xAB, stripped[400]); // pixel data untouched

        var document = TiffDocument.Open(new MemoryStream(stripped));
        TiffIfd ifd0 = Assert.Single(document.ReadIfdChain());
        Assert.Equal(new ushort[] { 256, 257, 273 }, ifd0.Entries.Select(e => e.Tag));
    }
}

public class PhotoshopResourceBlockTests
{
    [Fact]
    public void Removes_only_metadata_resources()
    {
        byte[] data = [.. PhotoshopResource(0x03ED, [1, 2, 3]), .. PhotoshopResource(0x0404, [4]), .. PhotoshopResource(0x0424, [5, 6])];

        Assert.True(PhotoshopResourceBlock.TryParse(data, out var block));
        Assert.Equal(MetadataKinds.Iptc | MetadataKinds.Xmp, block.Metadata);

        Assert.True(PhotoshopResourceBlock.TryParse(block.WithoutMetadata(), out var filtered));
        Assert.Equal(new ushort[] { 0x03ED }, filtered.ResourceIds);
    }

    [Fact]
    public void Rejects_corrupt_data() => Assert.False(PhotoshopResourceBlock.TryParse(new byte[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12 }, out _));
}

public class ImageFormatRegistryTests
{
    private readonly ImageFormatRegistry _registry = ImageFormatRegistry.CreateDefault();

    [Fact]
    public void Resolves_each_format()
    {
        Assert.IsType<JpegFormatHandler>(_registry.Resolve(new MemoryStream(Jpeg())));
        Assert.IsType<PngFormatHandler>(_registry.Resolve(new MemoryStream(Png())));
        Assert.IsType<WebPFormatHandler>(_registry.Resolve(new MemoryStream(WebP())));
        Assert.IsType<TiffFormatHandler>(_registry.Resolve(new MemoryStream(Tiff())));
    }

    [Fact]
    public void Returns_null_for_unknown_data() => Assert.Null(_registry.Resolve(new MemoryStream("GIF89a"u8.ToArray())));
}
