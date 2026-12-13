namespace ExifScrubber.Core.Application;

/// <summary>Abstracts how the user is asked and told things (message boxes, console, tests).</summary>
public interface IUserInteraction {
  /// <summary>Asks the user to confirm the irreversible removal. Returns true for "Yes".</summary>
  bool ConfirmRemoval(int fileCount);

  /// <summary>Tells the user which files could not be processed.</summary>
  void ReportFailures(IReadOnlyCollection<RemovalResult> failures);

  /// <summary>
  /// Tells the user the command stopped because of a bug or an environment problem rather than a problem
  /// with a particular file. Implementations must not throw.
  /// </summary>
  void ReportUnexpectedError(Exception exception);
}
