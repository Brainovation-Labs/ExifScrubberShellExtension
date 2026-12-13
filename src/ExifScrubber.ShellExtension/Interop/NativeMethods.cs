using System.Runtime.InteropServices;

namespace ExifScrubber.ShellExtension.Interop;

internal static partial class NativeMethods {
  public const uint MB_OK = 0x00000000;
  public const uint MB_YESNO = 0x00000004;
  public const uint MB_ICONWARNING = 0x00000030;
  public const uint MB_ICONERROR = 0x00000010;
  public const uint MB_DEFBUTTON2 = 0x00000100;
  public const uint MB_SETFOREGROUND = 0x00010000;
  public const uint MB_TOPMOST = 0x00040000;
  public const int IDYES = 6;

  public const uint GET_MODULE_HANDLE_EX_FLAG_FROM_ADDRESS = 0x4;
  public const uint GET_MODULE_HANDLE_EX_FLAG_UNCHANGED_REFCOUNT = 0x2;

  [LibraryImport("user32.dll", EntryPoint = "MessageBoxW", StringMarshalling = StringMarshalling.Utf16)]
  public static partial int MessageBox(nint hWnd, string text, string caption, uint type);

  [LibraryImport("user32.dll")]
  public static partial nint GetForegroundWindow();

  [LibraryImport("kernel32.dll", EntryPoint = "GetModuleHandleExW", SetLastError = true)]
  [return: MarshalAs(UnmanagedType.Bool)]
  public static partial bool GetModuleHandleEx(uint flags, nint address, out nint module);

  [LibraryImport("kernel32.dll", EntryPoint = "GetModuleFileNameW", SetLastError = true)]
  public static unsafe partial uint GetModuleFileName(nint module, char* fileName, uint size);
}
