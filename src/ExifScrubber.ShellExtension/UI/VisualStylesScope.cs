using ExifScrubber.ShellExtension.ComServer;
using ExifScrubber.ShellExtension.Interop;

namespace ExifScrubber.ShellExtension.UI;

/// <summary>
/// Activates Common Controls 6 for windows created inside the scope, so the dialog's buttons and fields get the
/// current Windows look instead of the Windows 2000 one. An EXE opts in through its manifest, but this DLL runs
/// inside dllhost.exe (Windows 11) or explorer.exe (Windows 10) and cannot change theirs, so it activates its own
/// manifest, shipped next to the DLL, around the code that creates windows. If the manifest is missing the scope
/// does nothing and the dialog still works, just with the old look.
/// </summary>
internal sealed class VisualStylesScope : IDisposable {
  public const string ManifestFileName = "ExifScrubber.VisualStyles.manifest";

  // Created once per process and never released: it is tiny and the DLL is never unloaded (see DllCanUnloadNow).
  private static readonly Lazy<nint> Context = new(CreateContext);

  private readonly nuint _cookie;
  private readonly bool _active;

  private VisualStylesScope(nuint cookie, bool active) {
    _cookie = cookie;
    _active = active;
  }

  public static VisualStylesScope Enter() {
    nint context = Context.Value;
    if (context != NativeMethods.INVALID_HANDLE_VALUE && NativeMethods.ActivateActCtx(context, out nuint cookie)) {
      return new VisualStylesScope(cookie, active: true);
    }

    return new VisualStylesScope(0, active: false);
  }

  public void Dispose() {
    if (_active) {
      _ = NativeMethods.DeactivateActCtx(0, _cookie);
    }
  }

  private static unsafe nint CreateContext() {
    string? directory = ModuleInfo.Directory;
    string? manifest = directory is null ? null : Path.Combine(directory, ManifestFileName);
    if (manifest is null || !File.Exists(manifest)) {
      return NativeMethods.INVALID_HANDLE_VALUE;
    }

    fixed (char* source = manifest) {
      NativeMethods.ACTCTXW request = new() {
        cbSize = (uint)sizeof(NativeMethods.ACTCTXW),
        lpSource = source,
      };
      return NativeMethods.CreateActCtx(ref request);
    }
  }
}
