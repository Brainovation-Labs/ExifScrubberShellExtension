namespace ExifScrubber.Core.Formats;

/// <summary>Chooses the <see cref="IImageFormatHandler"/> able to process a stream.</summary>
public interface IImageFormatResolver
{
    /// <summary>Returns the matching handler, or null when the format is not supported.</summary>
    IImageFormatHandler? Resolve(Stream source);
}
