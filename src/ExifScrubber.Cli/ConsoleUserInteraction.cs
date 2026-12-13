using ExifScrubber.Core;
using ExifScrubber.Core.Application;
using ExifScrubber.Core.Diagnostics;

namespace ExifScrubber.Cli;

/// <summary>Console implementation of <see cref="IUserInteraction"/>.</summary>
internal sealed class ConsoleUserInteraction(bool assumeYes, DiagnosticsSettings settings, FileLogger logger) : IUserInteraction {
  public bool ConfirmRemoval(int fileCount) {
    Console.WriteLine(UserMessages.Confirmation(fileCount));
    if (assumeYes) {
      return true;
    }

    Console.Write("[y/N] ");
    string? answer = Console.ReadLine();
    return answer is not null && (answer.Equals("y", StringComparison.OrdinalIgnoreCase) || answer.Equals("yes", StringComparison.OrdinalIgnoreCase));
  }

  public void ReportFailures(IReadOnlyCollection<RemovalResult> failures) =>
      Console.Error.WriteLine(UserMessages.Failures(failures, int.MaxValue, settings.DebugMode, logger.CurrentLogFile).ToText());

  public void ReportUnexpectedError(Exception exception) {
    try {
      Console.Error.WriteLine(UserMessages.UnexpectedError(exception, settings.DebugMode, logger.CurrentLogFile).ToText());
#pragma warning disable CA1031 // Nothing useful is left to do if the console itself is broken.
    } catch (Exception) {
#pragma warning restore CA1031
    }
  }
}
