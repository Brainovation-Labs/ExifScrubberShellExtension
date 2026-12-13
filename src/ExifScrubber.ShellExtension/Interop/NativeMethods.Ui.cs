using System.Runtime.InteropServices;

namespace ExifScrubber.ShellExtension.Interop;

/// <summary>Win32 windowing, GDI, clipboard and activation context calls used by the error dialog.</summary>
internal static unsafe partial class NativeMethods {
  // Window and dialog styles
  public const uint WS_POPUP = 0x80000000;
  public const uint WS_CHILD = 0x40000000;
  public const uint WS_VISIBLE = 0x10000000;
  public const uint WS_CAPTION = 0x00C00000;
  public const uint WS_BORDER = 0x00800000;
  public const uint WS_VSCROLL = 0x00200000;
  public const uint WS_HSCROLL = 0x00100000;
  public const uint WS_SYSMENU = 0x00080000;
  public const uint WS_GROUP = 0x00020000;
  public const uint WS_TABSTOP = 0x00010000;
  public const uint WS_EX_DLGMODALFRAME = 0x00000001;
  public const uint WS_EX_TOPMOST = 0x00000008;
  public const uint WS_EX_CLIENTEDGE = 0x00000200;
  public const uint DS_SETFONT = 0x0040;
  public const uint DS_MODALFRAME = 0x0080;
  public const uint DS_CENTERMOUSE = 0x1000;

  // Control styles
  public const uint SS_LEFT = 0x0000;
  public const uint SS_ICON = 0x0003;
  public const uint SS_REALSIZECONTROL = 0x0040;
  public const uint SS_NOPREFIX = 0x0080;
  public const uint SS_EDITCONTROL = 0x2000;
  public const uint ES_MULTILINE = 0x0004;
  public const uint ES_AUTOVSCROLL = 0x0040;
  public const uint ES_AUTOHSCROLL = 0x0080;
  public const uint ES_READONLY = 0x0800;
  public const uint BS_DEFPUSHBUTTON = 0x0001;

  // Messages
  public const uint WM_CLOSE = 0x0010;
  public const uint WM_SETFONT = 0x0030;
  public const uint WM_GETFONT = 0x0031;
  public const uint WM_CONTEXTMENU = 0x007B;
  public const uint WM_INITDIALOG = 0x0110;
  public const uint WM_COMMAND = 0x0111;
  public const uint STM_SETICON = 0x0170;

  public const int IDOK = 1;
  public const int IDCANCEL = 2;
  public const int GWLP_WNDPROC = -4;
  public const nint HWND_TOPMOST = -1;
  public const nint IDI_ERROR = 32513;
  public const nint DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2 = -4;
  public const nint INVALID_HANDLE_VALUE = -1;
  public const uint MONITOR_DEFAULTTONEAREST = 2;

  public const uint DT_WORDBREAK = 0x0010;
  public const uint DT_EXPANDTABS = 0x0040;
  public const uint DT_CALCRECT = 0x0400;
  public const uint DT_NOPREFIX = 0x0800;
  public const uint DT_EDITCONTROL = 0x2000;

  public const uint MF_STRING = 0x0000;
  public const uint TPM_RIGHTBUTTON = 0x0002;
  public const uint TPM_NONOTIFY = 0x0080;
  public const uint TPM_RETURNCMD = 0x0100;

  public const uint CF_UNICODETEXT = 13;
  public const uint GMEM_MOVEABLE = 0x0002;

  [StructLayout(LayoutKind.Sequential)]
  public struct RECT {
    public int Left;
    public int Top;
    public int Right;
    public int Bottom;

    public readonly int Width => Right - Left;

    public readonly int Height => Bottom - Top;
  }

  [StructLayout(LayoutKind.Sequential)]
  public struct MONITORINFO {
    public uint cbSize;
    public RECT rcMonitor;
    public RECT rcWork;
    public uint dwFlags;
  }

  [StructLayout(LayoutKind.Sequential)]
  public struct ACTCTXW {
    public uint cbSize;
    public uint dwFlags;
    public char* lpSource;
    public ushort wProcessorArchitecture;
    public ushort wLangId;
    public char* lpAssemblyDirectory;
    public char* lpResourceName;
    public char* lpApplicationName;
    public nint hModule;
  }

  [LibraryImport("user32.dll", EntryPoint = "DialogBoxIndirectParamW", SetLastError = true)]
  public static partial nint DialogBoxIndirectParam(nint instance, void* template, nint parent, delegate* unmanaged<nint, uint, nint, nint, nint> dialogProc, nint initParam);

  [LibraryImport("user32.dll")]
  [return: MarshalAs(UnmanagedType.Bool)]
  public static partial bool EndDialog(nint dialog, nint result);

  [LibraryImport("user32.dll", EntryPoint = "CreateWindowExW", StringMarshalling = StringMarshalling.Utf16, SetLastError = true)]
  public static partial nint CreateWindowEx(uint exStyle, string className, string? windowName, uint style, int x, int y, int width, int height, nint parent, nint menuOrId, nint instance, nint param);

  [LibraryImport("user32.dll", EntryPoint = "SendMessageW")]
  public static partial nint SendMessage(nint window, uint message, nint wParam, nint lParam);

  [LibraryImport("user32.dll", EntryPoint = "SetWindowLongPtrW", SetLastError = true)]
  public static partial nint SetWindowLongPtr(nint window, int index, nint value);

  [LibraryImport("user32.dll", EntryPoint = "CallWindowProcW")]
  public static partial nint CallWindowProc(nint previousProc, nint window, uint message, nint wParam, nint lParam);

  [LibraryImport("user32.dll", EntryPoint = "DefWindowProcW")]
  public static partial nint DefWindowProc(nint window, uint message, nint wParam, nint lParam);

  [LibraryImport("user32.dll")]
  [return: MarshalAs(UnmanagedType.Bool)]
  public static partial bool SetWindowPos(nint window, nint insertAfter, int x, int y, int width, int height, uint flags);

  [LibraryImport("user32.dll")]
  [return: MarshalAs(UnmanagedType.Bool)]
  public static partial bool GetWindowRect(nint window, out RECT rect);

  [LibraryImport("user32.dll")]
  [return: MarshalAs(UnmanagedType.Bool)]
  public static partial bool GetClientRect(nint window, out RECT rect);

  [LibraryImport("user32.dll")]
  public static partial nint MonitorFromWindow(nint window, uint flags);

  [LibraryImport("user32.dll", EntryPoint = "GetMonitorInfoW")]
  [return: MarshalAs(UnmanagedType.Bool)]
  public static partial bool GetMonitorInfo(nint monitor, ref MONITORINFO info);

  [LibraryImport("user32.dll")]
  public static partial uint GetDpiForWindow(nint window);

  [LibraryImport("user32.dll")]
  public static partial nint SetThreadDpiAwarenessContext(nint context);

  [LibraryImport("user32.dll")]
  [return: MarshalAs(UnmanagedType.Bool)]
  public static partial bool SetForegroundWindow(nint window);

  [LibraryImport("user32.dll")]
  public static partial nint SetFocus(nint window);

  [LibraryImport("user32.dll")]
  [return: MarshalAs(UnmanagedType.Bool)]
  public static partial bool MessageBeep(uint type);

  [LibraryImport("user32.dll")]
  public static partial nint GetDC(nint window);

  [LibraryImport("user32.dll")]
  public static partial int ReleaseDC(nint window, nint dc);

  [LibraryImport("user32.dll", EntryPoint = "DrawTextW", StringMarshalling = StringMarshalling.Utf16)]
  public static partial int DrawText(nint dc, string text, int length, ref RECT rect, uint format);

  [LibraryImport("gdi32.dll")]
  public static partial nint SelectObject(nint dc, nint gdiObject);

  [LibraryImport("user32.dll", EntryPoint = "LoadIconW")]
  public static partial nint LoadIcon(nint instance, nint name);

  [LibraryImport("user32.dll")]
  [return: MarshalAs(UnmanagedType.Bool)]
  public static partial bool DestroyIcon(nint icon);

  [LibraryImport("comctl32.dll")]
  public static partial int LoadIconWithScaleDown(nint instance, nint name, int width, int height, out nint icon);

  [LibraryImport("user32.dll")]
  public static partial nint CreatePopupMenu();

  [LibraryImport("user32.dll", EntryPoint = "AppendMenuW", StringMarshalling = StringMarshalling.Utf16)]
  [return: MarshalAs(UnmanagedType.Bool)]
  public static partial bool AppendMenu(nint menu, uint flags, nuint id, string text);

  [LibraryImport("user32.dll")]
  public static partial int TrackPopupMenuEx(nint menu, uint flags, int x, int y, nint window, nint parameters);

  [LibraryImport("user32.dll")]
  [return: MarshalAs(UnmanagedType.Bool)]
  public static partial bool DestroyMenu(nint menu);

  [LibraryImport("user32.dll", SetLastError = true)]
  [return: MarshalAs(UnmanagedType.Bool)]
  public static partial bool OpenClipboard(nint owner);

  [LibraryImport("user32.dll")]
  [return: MarshalAs(UnmanagedType.Bool)]
  public static partial bool EmptyClipboard();

  [LibraryImport("user32.dll")]
  public static partial nint SetClipboardData(uint format, nint memory);

  [LibraryImport("user32.dll")]
  [return: MarshalAs(UnmanagedType.Bool)]
  public static partial bool CloseClipboard();

  [LibraryImport("kernel32.dll")]
  public static partial nint GlobalAlloc(uint flags, nuint bytes);

  [LibraryImport("kernel32.dll")]
  public static partial void* GlobalLock(nint memory);

  [LibraryImport("kernel32.dll")]
  [return: MarshalAs(UnmanagedType.Bool)]
  public static partial bool GlobalUnlock(nint memory);

  [LibraryImport("kernel32.dll")]
  public static partial nint GlobalFree(nint memory);

  [LibraryImport("kernel32.dll", EntryPoint = "CreateActCtxW", SetLastError = true)]
  public static partial nint CreateActCtx(ref ACTCTXW context);

  [LibraryImport("kernel32.dll", SetLastError = true)]
  [return: MarshalAs(UnmanagedType.Bool)]
  public static partial bool ActivateActCtx(nint context, out nuint cookie);

  [LibraryImport("kernel32.dll", SetLastError = true)]
  [return: MarshalAs(UnmanagedType.Bool)]
  public static partial bool DeactivateActCtx(uint flags, nuint cookie);
}
