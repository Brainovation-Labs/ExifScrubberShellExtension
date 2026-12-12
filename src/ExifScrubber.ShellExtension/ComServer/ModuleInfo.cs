using ExifScrubber.ShellExtension.Interop;

namespace ExifScrubber.ShellExtension.ComServer;

/// <summary>Information about this DLL as loaded into the host process.</summary>
internal static class ModuleInfo
{
    private static readonly Lazy<string?> DirectoryValue = new(ResolveDirectory);

    /// <summary>The folder containing this DLL (the install folder), or null if it cannot be determined.</summary>
    public static string? Directory => DirectoryValue.Value;

    private static unsafe string? ResolveDirectory()
    {
        const uint flags = NativeMethods.GET_MODULE_HANDLE_EX_FLAG_FROM_ADDRESS | NativeMethods.GET_MODULE_HANDLE_EX_FLAG_UNCHANGED_REFCOUNT;
        if (!NativeMethods.GetModuleHandleEx(flags, DllExports.ModuleAnchor, out nint module))
        {
            return null;
        }

        const int capacity = 32768;
        char[] buffer = new char[capacity];
        fixed (char* pointer = buffer)
        {
            uint length = NativeMethods.GetModuleFileName(module, pointer, capacity);
            return length is 0 or >= capacity ? null : Path.GetDirectoryName(new string(buffer, 0, (int)length));
        }
    }
}
