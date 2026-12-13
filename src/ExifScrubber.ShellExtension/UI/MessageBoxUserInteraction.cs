using ExifScrubber.Core;
using ExifScrubber.Core.Application;
using ExifScrubber.Core.Diagnostics;
using ExifScrubber.ShellExtension.Interop;

namespace ExifScrubber.ShellExtension.UI;

/// <summary>
/// Win32 implementation of <see cref="IUserInteraction"/>: a message box for the confirmation and
/// <see cref="ErrorDialog"/> for errors, falling back to a message box if the dialog cannot be created.
/// </summary>
internal sealed class MessageBoxUserInteraction(DiagnosticsSettings settings, FileLogger logger) : IUserInteraction {
  public bool ConfirmRemoval(int fileCount) {
    // Owned by the Explorer window the command was invoked from, defaulting to "No".
    int answer = NativeMethods.MessageBox(
        NativeMethods.GetForegroundWindow(),
        UserMessages.Confirmation(fileCount),
        UserMessages.CommandTitle,
        NativeMethods.MB_YESNO | NativeMethods.MB_ICONWARNING | NativeMethods.MB_DEFBUTTON2 | NativeMethods.MB_SETFOREGROUND);
    return answer == NativeMethods.IDYES;
  }

  public void ReportFailures(IReadOnlyCollection<RemovalResult> failures) =>
      ShowError(UserMessages.Failures(failures, includeDetails: settings.DebugMode, logFile: logger.CurrentLogFile));

  public void ReportUnexpectedError(Exception exception) {
    try {
      ShowError(UserMessages.UnexpectedError(exception, settings.DebugMode, logger.CurrentLogFile));
#pragma warning disable CA1031 // Reporting an error must not raise another one inside Explorer.
    } catch (Exception) {
#pragma warning restore CA1031
    }
  }

  // May run on the worker thread, so the dialog is not owned by an Explorer window. Both the dialog and the
  // fallback block until the user clicks OK; RemoveMetadataCommand keeps the host process alive until then.
  private void ShowError(ErrorReport report) {
    bool shown;
    try {
      shown = ErrorDialog.Show(UserMessages.CommandTitle, report);
#pragma warning disable CA1031 // Any failure in the custom dialog falls back to the plain message box below.
    } catch (Exception ex) {
#pragma warning restore CA1031
      logger.Warn("The error dialog failed; falling back to a message box.", ex);
      shown = false;
    }

    if (!shown) {
      _ = NativeMethods.MessageBox(
          0,
          report.ToText(),
          UserMessages.CommandTitle,
          NativeMethods.MB_OK | NativeMethods.MB_ICONERROR | NativeMethods.MB_SETFOREGROUND | NativeMethods.MB_TOPMOST);
    }
  }
}
