using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using ExifScrubber.Core.Application;
using ExifScrubber.Core.Diagnostics;
using ExifScrubber.ShellExtension.ComServer;
using ExifScrubber.ShellExtension.Interop;

namespace ExifScrubber.ShellExtension.Commands;

/// <summary>
/// Adapter between Explorer's <see cref="IExplorerCommand"/> and <see cref="RemoveMetadataWorkflow"/>.
/// The same class serves the Windows 11 context menu (via the sparse package) and the Windows 10
/// context menu (via an ExplorerCommandHandler registry verb).
/// </summary>
[GeneratedComClass]
internal sealed partial class RemoveMetadataCommand : IExplorerCommand {
  private readonly RemoveMetadataWorkflow _workflow;
  private readonly IUserInteraction _interaction;
  private readonly ILogger _logger;
  private readonly string? _iconPath;

  public RemoveMetadataCommand(RemoveMetadataWorkflow workflow, IUserInteraction interaction, ILogger logger, string? iconPath) {
    _workflow = workflow;
    _interaction = interaction;
    _logger = logger;
    _iconPath = iconPath;
  }

  public int GetTitle(nint psiItemArray, out nint ppszName) => ReturnString(UserMessages.CommandTitle, out ppszName);

  public int GetIcon(nint psiItemArray, out nint ppszIcon) {
    if (_iconPath is null) {
      ppszIcon = 0;
      return HResults.E_NOTIMPL;
    }

    return ReturnString(_iconPath, out ppszIcon);
  }

  public int GetToolTip(nint psiItemArray, out nint ppszInfotip) => ReturnString(UserMessages.CommandToolTip, out ppszInfotip);

  public int GetCanonicalName(out Guid pguidCommandName) {
    pguidCommandName = ShellExtensionIdentity.CanonicalVerb;
    return HResults.S_OK;
  }

  /// <summary>Shows the command only when the selection contains a file with EXIF, IPTC or XMP.</summary>
  public int GetState(nint psiItemArray, bool fOkToBeSlow, out ExplorerCommandState pCmdState) {
    pCmdState = ExplorerCommandState.Hidden;
    try {
      IReadOnlyList<string> paths = ShellSelectionReader.ReadPaths(psiItemArray);
      if (_workflow.HasRemovableMetadata(paths)) {
        pCmdState = ExplorerCommandState.Enabled;
      }
#pragma warning disable CA1031 // Exceptions must never cross into Explorer; the command just stays hidden.
    } catch (Exception ex) {
#pragma warning restore CA1031
      _logger.Warn("Could not decide whether to show the command; hiding it.", ex);
    }

    return HResults.S_OK;
  }

  /// <summary>
  /// Runs when the menu item is clicked. Confirms on Explorer's thread, then processes the files on a worker
  /// thread (waited on when hosted in a COM surrogate). Any failure is logged and shown to the user, and S_OK goes back to Explorer either way: the
  /// failure has been handled, and an error HRESULT here only makes Explorer show a vague error of its own.
  /// </summary>
  public int Invoke(nint psiItemArray, nint pbc) {
    try {
      IReadOnlyList<string> paths = ShellSelectionReader.ReadPaths(psiItemArray);
      _logger.Info($"Command invoked for {paths.Count} file(s).");
      if (!_workflow.Confirm(paths)) {
        return HResults.S_OK;
      }

      // File I/O runs off Explorer's UI thread so large images do not freeze the window. The thread is a
      // foreground thread so the host process cannot exit halfway through a batch.
      Thread worker = new(() => RunGuarded("processing the selected files", () => _workflow.Process(paths))) {
        Name = "ExifScrubber worker",
        IsBackground = false,
      };
      worker.Start();

      // On Windows 11 this object lives in a dllhost.exe COM surrogate. Once Invoke returns, Explorer
      // releases the command and COM shuts the surrogate down, foreground thread or not, which would kill
      // the batch and close any error box before the user has read it. Holding the call open until the
      // worker finishes (including the user clicking OK) keeps the process alive. Explorer stays
      // responsive because COM pumps its messages while it waits on an out-of-process call. On Windows 10
      // the command runs inside explorer.exe itself, which outlives the worker, so it returns at once.
      if (HostProcess.IsComSurrogate) {
        worker.Join();
      }
#pragma warning disable CA1031 // Exceptions must never cross into Explorer.
    } catch (Exception ex) {
#pragma warning restore CA1031
      HandleUnexpected("starting the command", ex);
    }

    return HResults.S_OK;
  }

  /// <summary>
  /// Runs work on the worker thread. An exception escaping a thread this DLL started would terminate the
  /// whole host process (Explorer on Windows 10), so nothing is allowed to escape.
  /// </summary>
  private void RunGuarded(string stage, Action work) {
    try {
      work();
#pragma warning disable CA1031 // See above: an unhandled exception here takes Explorer down with it.
    } catch (Exception ex) {
#pragma warning restore CA1031
      HandleUnexpected(stage, ex);
    }
  }

  private void HandleUnexpected(string stage, Exception exception) {
    _logger.Error($"Unexpected failure while {stage}.", exception);
    _interaction.ReportUnexpectedError(exception);
  }

  public int GetFlags(out ExplorerCommandFlags pFlags) {
    pFlags = ExplorerCommandFlags.Default;
    return HResults.S_OK;
  }

  public int EnumSubCommands(out nint ppEnum) {
    ppEnum = 0;
    return HResults.E_NOTIMPL;
  }

  /// <summary>Returns a string the caller frees with CoTaskMemFree.</summary>
  private static int ReturnString(string value, out nint pointer) {
    pointer = Marshal.StringToCoTaskMemUni(value);
    return HResults.S_OK;
  }
}
