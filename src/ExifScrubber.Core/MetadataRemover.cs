using ExifScrubber.Core.Diagnostics;
using ExifScrubber.Core.Formats;
using ExifScrubber.Core.IO;

namespace ExifScrubber.Core;

/// <inheritdoc />
public sealed class MetadataRemover : IMetadataRemover {
  private const int ProbeBufferSize = 4096;

  private readonly IImageFormatResolver _resolver;
  private readonly IFileRewriter _rewriter;
  private readonly ILogger _logger;

  public MetadataRemover(IImageFormatResolver resolver, IFileRewriter rewriter, ILogger? logger = null) {
    _resolver = resolver ?? throw new ArgumentNullException(nameof(resolver));
    _rewriter = rewriter ?? throw new ArgumentNullException(nameof(rewriter));
    _logger = logger ?? NullLogger.Instance;
  }

  /// <summary>Creates a remover with every built-in format and atomic file replacement.</summary>
  public static MetadataRemover CreateDefault(ILogger? logger = null) => new(ImageFormatRegistry.CreateDefault(), new AtomicFileRewriter(), logger);

  public MetadataKinds Probe(string path) {
    try {
      return Inspect(path).Metadata;
#pragma warning disable CA1031 // Probing must never throw: it runs inside Explorer.
    } catch (Exception ex) {
#pragma warning restore CA1031
      // Expected for locked, missing or corrupt files, so only worth recording while debugging.
      _logger.Debug($"Could not probe {path}; treating it as having no metadata.", ex);
      return MetadataKinds.None;
    }
  }

  public RemovalResult Remove(string path) {
    try {
      (IImageFormatHandler? handler, MetadataKinds before) = Inspect(path);
      if (handler is null) {
        return new RemovalResult(path, RemovalOutcome.UnsupportedFormat);
      }

      if (before == MetadataKinds.None) {
        return new RemovalResult(path, RemovalOutcome.NoMetadata);
      }

      _rewriter.Rewrite(path, handler.Strip);

      MetadataKinds after = Inspect(path).Metadata;
      return after == MetadataKinds.None
          ? new RemovalResult(path, RemovalOutcome.Removed, before)
          : new RemovalResult(path, RemovalOutcome.Failed, before & ~after, $"Some metadata could not be removed ({after.ToDisplayString()}).");
#pragma warning disable CA1031 // Any failure is reported per file instead of aborting a batch.
    } catch (Exception ex) {
#pragma warning restore CA1031
      return new RemovalResult(path, RemovalOutcome.Failed, Error: ex.Message, Exception: ex);
    }
  }

  private (IImageFormatHandler? Handler, MetadataKinds Metadata) Inspect(string path) {
    using FileStream stream = new(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, ProbeBufferSize);
    IImageFormatHandler? handler = _resolver.Resolve(stream);
    return handler is null ? (null, MetadataKinds.None) : (handler, handler.Detect(stream));
  }
}
