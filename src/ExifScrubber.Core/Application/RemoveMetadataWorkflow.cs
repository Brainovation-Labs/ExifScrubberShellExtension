using System.Diagnostics;
using ExifScrubber.Core.Diagnostics;

namespace ExifScrubber.Core.Application;

/// <summary>
/// The "Remove EXIF/IPTC/XMP Metadata" use case, independent of how it is hosted
/// (Explorer command, command line, tests).
/// </summary>
public sealed class RemoveMetadataWorkflow {
  /// <summary>Maximum files probed when deciding whether to show the command.</summary>
  public const int DefaultProbeLimit = 32;

  private readonly IMetadataRemover _remover;
  private readonly IUserInteraction _interaction;
  private readonly ILogger _logger;
  private readonly int _probeLimit;

  public RemoveMetadataWorkflow(IMetadataRemover remover, IUserInteraction interaction, ILogger? logger = null, int probeLimit = DefaultProbeLimit) {
    _remover = remover ?? throw new ArgumentNullException(nameof(remover));
    _interaction = interaction ?? throw new ArgumentNullException(nameof(interaction));
    _logger = logger ?? NullLogger.Instance;
    ArgumentOutOfRangeException.ThrowIfLessThan(probeLimit, 1);
    _probeLimit = probeLimit;
  }

  /// <summary>
  /// True when at least one file has removable metadata. Large selections are only partially
  /// probed to keep the context menu fast; if the probed files have none the command is still offered.
  /// </summary>
  public bool HasRemovableMetadata(IReadOnlyList<string> paths) {
    ArgumentNullException.ThrowIfNull(paths);
    for (int i = 0; i < paths.Count && i < _probeLimit; i++) {
      MetadataKinds kinds = _remover.Probe(paths[i]);
      if (kinds != MetadataKinds.None) {
        _logger.Debug($"Showing the command: {paths[i]} has {kinds.ToDisplayString()}.");
        return true;
      }
    }

    bool show = paths.Count > _probeLimit;
    _logger.Debug(show
        ? $"Showing the command: none of the first {_probeLimit} of {paths.Count} files have metadata, but the rest were not probed."
        : $"Hiding the command: none of the {paths.Count} selected file(s) have metadata.");
    return show;
  }

  /// <summary>Asks for confirmation. Must be called on the thread that owns the UI.</summary>
  public bool Confirm(IReadOnlyList<string> paths) {
    ArgumentNullException.ThrowIfNull(paths);
    if (paths.Count == 0) {
      _logger.Warn("The command was invoked with no file system paths in the selection; nothing to do.");
      return false;
    }

    bool confirmed = _interaction.ConfirmRemoval(paths.Count);
    _logger.Info($"User {(confirmed ? "confirmed" : "declined")} metadata removal for {paths.Count} file(s).");
    return confirmed;
  }

  /// <summary>
  /// Removes metadata from every file and reports any failures. A failure on one file, including an
  /// unexpected exception, never stops the rest of the batch.
  /// </summary>
  public IReadOnlyList<RemovalResult> Process(IReadOnlyList<string> paths) {
    ArgumentNullException.ThrowIfNull(paths);
    Stopwatch timer = Stopwatch.StartNew();
    List<RemovalResult> results = new(paths.Count);
    foreach (string path in paths) {
      RemovalResult result = RemoveOne(path);
      Log(result);
      results.Add(result);
    }

    List<RemovalResult> failures = results.Where(r => r.IsFailure).ToList();
    _logger.Info($"Processed {results.Count} file(s) in {timer.ElapsedMilliseconds} ms: " +
        $"{results.Count(r => r.Outcome == RemovalOutcome.Removed)} cleaned, " +
        $"{results.Count(r => r.Outcome is RemovalOutcome.NoMetadata or RemovalOutcome.UnsupportedFormat)} skipped, " +
        $"{failures.Count} failed.");

    if (failures.Count > 0) {
      _interaction.ReportFailures(failures);
    }

    return results;
  }

  /// <summary>Confirms, then processes. Returns an empty list when the user declines.</summary>
  public IReadOnlyList<RemovalResult> Run(IReadOnlyList<string> paths) => Confirm(paths) ? Process(paths) : [];

  private RemovalResult RemoveOne(string path) {
    try {
      return _remover.Remove(path);
#pragma warning disable CA1031 // IMetadataRemover.Remove should not throw; if it does, fail this file and carry on.
    } catch (Exception ex) {
#pragma warning restore CA1031
      return new RemovalResult(path, RemovalOutcome.Failed, Error: "An unexpected error occurred.", Exception: ex);
    }
  }

  private void Log(RemovalResult result) {
    switch (result.Outcome) {
      case RemovalOutcome.Removed:
        _logger.Info($"Removed {result.Removed.ToDisplayString()} from {result.Path}.");
        break;
      case RemovalOutcome.NoMetadata:
        _logger.Info($"Skipped {result.Path}: no EXIF, IPTC or XMP found.");
        break;
      case RemovalOutcome.UnsupportedFormat:
        _logger.Info($"Skipped {result.Path}: not a supported image format.");
        break;
      default:
        _logger.Error($"Failed to remove metadata from {result.Path}: {result.Error} The file was left unchanged.", result.Exception);
        break;
    }
  }
}
