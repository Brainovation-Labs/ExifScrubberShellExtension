namespace ExifScrubber.Core;

public enum RemovalOutcome {
  /// <summary>Metadata was found and removed.</summary>
  Removed,

  /// <summary>The file is supported but had no EXIF, IPTC or XMP.</summary>
  NoMetadata,

  /// <summary>The file is not an image format this library understands.</summary>
  UnsupportedFormat,

  /// <summary>The file could not be read, parsed or written. It was left unchanged.</summary>
  Failed,
}

/// <summary>The outcome of removing metadata from one file.</summary>
/// <param name="Error">A short, user facing reason when <see cref="Outcome"/> is <see cref="RemovalOutcome.Failed"/>.</param>
/// <param name="Exception">The exception behind a failure, if there was one. Logged, never shown in Release mode.</param>
public sealed record RemovalResult(
    string Path, RemovalOutcome Outcome, MetadataKinds Removed = MetadataKinds.None, string? Error = null, Exception? Exception = null) {
  public bool IsFailure => Outcome == RemovalOutcome.Failed;
}
