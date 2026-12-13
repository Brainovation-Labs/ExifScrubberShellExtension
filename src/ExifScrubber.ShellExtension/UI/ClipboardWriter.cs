using ExifScrubber.ShellExtension.Interop;

namespace ExifScrubber.ShellExtension.UI;

/// <summary>Puts text on the Windows clipboard.</summary>
internal static class ClipboardWriter {
  private const int OpenAttempts = 10;

  /// <summary>Replaces the clipboard contents with <paramref name="text"/>. Returns false if the clipboard stayed busy.</summary>
  /// <param name="owner">The window that owns the clipboard data; the dialog.</param>
  public static unsafe bool SetText(nint owner, string text) {
    // Another program (a clipboard manager, a remote desktop client) can hold the clipboard open for a moment.
    bool opened = false;
    for (int attempt = 0; attempt < OpenAttempts && !opened; attempt++) {
      opened = NativeMethods.OpenClipboard(owner);
      if (!opened) {
        Thread.Sleep(20);
      }
    }

    if (!opened) {
      return false;
    }

    try {
      _ = NativeMethods.EmptyClipboard();

      nuint bytes = (nuint)((text.Length + 1) * sizeof(char));
      nint memory = NativeMethods.GlobalAlloc(NativeMethods.GMEM_MOVEABLE, bytes);
      if (memory == 0) {
        return false;
      }

      char* target = (char*)NativeMethods.GlobalLock(memory);
      if (target == null) {
        _ = NativeMethods.GlobalFree(memory);
        return false;
      }

      text.AsSpan().CopyTo(new Span<char>(target, text.Length));
      target[text.Length] = '\0';
      _ = NativeMethods.GlobalUnlock(memory);

      // On success the clipboard owns the memory; on failure it is still ours to free.
      if (NativeMethods.SetClipboardData(NativeMethods.CF_UNICODETEXT, memory) == 0) {
        _ = NativeMethods.GlobalFree(memory);
        return false;
      }

      return true;
    } finally {
      _ = NativeMethods.CloseClipboard();
    }
  }
}
