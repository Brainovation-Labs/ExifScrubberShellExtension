namespace ExifScrubber.Core;

/// <summary>Facade over format detection, parsing and safe file replacement.</summary>
public interface IMetadataRemover
{
    /// <summary>Returns the metadata found in the file; <see cref="MetadataKinds.None"/> if unreadable or unsupported. Never throws.</summary>
    MetadataKinds Probe(string path);

    /// <summary>Removes all EXIF, IPTC and XMP from the file. Never throws; failures are reported in the result.</summary>
    RemovalResult Remove(string path);
}
