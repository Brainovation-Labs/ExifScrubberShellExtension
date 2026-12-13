using System.Text;
using ExifScrubber.Core.Diagnostics;

namespace ExifScrubber.Core.Application;

/// <summary>Every user facing string, kept in one place so the shell extension and the CLI stay consistent.</summary>
public static class UserMessages {
  public const string CommandTitle = "Remove EXIF/IPTC/XMP Metadata";

  public const string CommandToolTip = "Permanently removes EXIF, IPTC and XMP metadata from the selected image files.";

  public static string Confirmation(int fileCount) => fileCount == 1
      ? "This will strip all EXIF, IPTC, or XMP metadata in this file. Are you sure you want to proceed? This cannot be undone."
      : $"This will strip all EXIF, IPTC, or XMP metadata in these {fileCount} files. Are you sure you want to proceed? This cannot be undone.";

  /// <param name="includeDetails">Debug mode: include the first failure's exception with its stack trace.</param>
  /// <param name="logFile">Where the details were logged, or null if there is no log.</param>
  public static ErrorReport Failures(IReadOnlyCollection<RemovalResult> failures, int maxListed = 10, bool includeDetails = false, string? logFile = null) {
    ArgumentNullException.ThrowIfNull(failures);

    StringBuilder text = new();
    text.Append("Metadata could not be removed from ")
        .Append(failures.Count == 1 ? "1 file" : $"{failures.Count} files")
        .AppendLine(". Those files were not changed.")
        .AppendLine();

    foreach (RemovalResult failure in failures.Take(maxListed)) {
      text.Append(Path.GetFileName(failure.Path)).Append(": ").AppendLine(failure.Error);
    }

    if (failures.Count > maxListed) {
      text.Append("...and ").Append(failures.Count - maxListed).AppendLine(" more.");
    }

    string? details = null;
    if (includeDetails && failures.FirstOrDefault(f => f.Exception is not null) is { Exception: { } exception } first) {
      details = $"{Path.GetFileName(first.Path)}:{Environment.NewLine}{ExceptionFormatter.Describe(exception, includeStackTrace: true)}";
    }

    return new ErrorReport(text.ToString(), logFile, details);
  }

  /// <param name="includeDetails">Debug mode: include the exception with its stack trace.</param>
  /// <param name="logFile">Where the details were logged, or null if there is no log.</param>
  public static ErrorReport UnexpectedError(Exception exception, bool includeDetails, string? logFile) {
    ArgumentNullException.ThrowIfNull(exception);

    return new ErrorReport(
        "Something went wrong and the command was stopped. Files that had not been processed yet were not changed, and no file is ever left half written.",
        logFile,
        includeDetails ? ExceptionFormatter.Describe(exception, includeStackTrace: true) : null);
  }
}
