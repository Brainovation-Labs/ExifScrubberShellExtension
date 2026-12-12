using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using ExifScrubber.Core.Application;
using ExifScrubber.ShellExtension.Interop;

namespace ExifScrubber.ShellExtension.Commands;

/// <summary>
/// Adapter between Explorer's <see cref="IExplorerCommand"/> and <see cref="RemoveMetadataWorkflow"/>.
/// The same class serves the Windows 11 context menu (via the sparse package) and the Windows 10
/// context menu (via an ExplorerCommandHandler registry verb).
/// </summary>
[GeneratedComClass]
internal sealed partial class RemoveMetadataCommand : IExplorerCommand
{
    private readonly RemoveMetadataWorkflow _workflow;
    private readonly string? _iconPath;

    public RemoveMetadataCommand(RemoveMetadataWorkflow workflow, string? iconPath)
    {
        _workflow = workflow;
        _iconPath = iconPath;
    }

    public int GetTitle(nint psiItemArray, out nint ppszName) => ReturnString(UserMessages.CommandTitle, out ppszName);

    public int GetIcon(nint psiItemArray, out nint ppszIcon)
    {
        if (_iconPath is null)
        {
            ppszIcon = 0;
            return HResults.E_NOTIMPL;
        }

        return ReturnString(_iconPath, out ppszIcon);
    }

    public int GetToolTip(nint psiItemArray, out nint ppszInfotip) => ReturnString(UserMessages.CommandToolTip, out ppszInfotip);

    public int GetCanonicalName(out Guid pguidCommandName)
    {
        pguidCommandName = ShellExtensionIdentity.CanonicalVerb;
        return HResults.S_OK;
    }

    /// <summary>Shows the command only when the selection contains a file with EXIF, IPTC or XMP.</summary>
    public int GetState(nint psiItemArray, bool fOkToBeSlow, out ExplorerCommandState pCmdState)
    {
        pCmdState = ExplorerCommandState.Hidden;
        try
        {
            IReadOnlyList<string> paths = ShellSelectionReader.ReadPaths(psiItemArray);
            if (_workflow.HasRemovableMetadata(paths))
            {
                pCmdState = ExplorerCommandState.Enabled;
            }
        }
#pragma warning disable CA1031 // Exceptions must never cross into Explorer; the command just stays hidden.
        catch (Exception)
#pragma warning restore CA1031
        {
        }

        return HResults.S_OK;
    }

    public int Invoke(nint psiItemArray, nint pbc)
    {
        try
        {
            IReadOnlyList<string> paths = ShellSelectionReader.ReadPaths(psiItemArray);
            if (!_workflow.Confirm(paths))
            {
                return HResults.S_OK;
            }

            // File I/O runs off Explorer's UI thread so large images do not freeze the window.
            var worker = new Thread(() => _workflow.Process(paths))
            {
                Name = "ExifScrubber worker",
                IsBackground = false,
            };
            worker.Start();
            return HResults.S_OK;
        }
#pragma warning disable CA1031 // Exceptions must never cross into Explorer.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            return ex.HResult < 0 ? ex.HResult : HResults.E_FAIL;
        }
    }

    public int GetFlags(out ExplorerCommandFlags pFlags)
    {
        pFlags = ExplorerCommandFlags.Default;
        return HResults.S_OK;
    }

    public int EnumSubCommands(out nint ppEnum)
    {
        ppEnum = 0;
        return HResults.E_NOTIMPL;
    }

    /// <summary>Returns a string the caller frees with CoTaskMemFree.</summary>
    private static int ReturnString(string value, out nint pointer)
    {
        pointer = Marshal.StringToCoTaskMemUni(value);
        return HResults.S_OK;
    }
}
