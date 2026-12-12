using ExifScrubber.Core;
using ExifScrubber.Core.Application;
using ExifScrubber.ShellExtension.Interop;

namespace ExifScrubber.ShellExtension.UI;

/// <summary>Win32 message box implementation of <see cref="IUserInteraction"/>.</summary>
internal sealed class MessageBoxUserInteraction : IUserInteraction
{
    public bool ConfirmRemoval(int fileCount)
    {
        // Owned by the Explorer window the command was invoked from, defaulting to "No".
        int answer = NativeMethods.MessageBox(
            NativeMethods.GetForegroundWindow(),
            UserMessages.Confirmation(fileCount),
            UserMessages.CommandTitle,
            NativeMethods.MB_YESNO | NativeMethods.MB_ICONWARNING | NativeMethods.MB_DEFBUTTON2 | NativeMethods.MB_SETFOREGROUND);
        return answer == NativeMethods.IDYES;
    }

    public void ReportFailures(IReadOnlyCollection<RemovalResult> failures)
    {
        // Called from the worker thread, so the box is not owned by an Explorer window.
        _ = NativeMethods.MessageBox(
            0,
            UserMessages.Failures(failures),
            UserMessages.CommandTitle,
            NativeMethods.MB_ICONERROR | NativeMethods.MB_SETFOREGROUND | NativeMethods.MB_TOPMOST);
    }
}
