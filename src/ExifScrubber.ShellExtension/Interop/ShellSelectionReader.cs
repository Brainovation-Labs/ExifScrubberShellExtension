using System.Runtime.InteropServices;

namespace ExifScrubber.ShellExtension.Interop;

/// <summary>Converts the IShellItemArray Explorer passes to a command into file system paths.</summary>
internal static class ShellSelectionReader
{
    /// <summary>Returns the file system paths of the selection; virtual items (e.g. in a ZIP) are skipped.</summary>
    public static IReadOnlyList<string> ReadPaths(nint shellItemArray)
    {
        if (shellItemArray == 0)
        {
            return [];
        }

        using var array = ComObjectScope<IShellItemArray>.Borrow(shellItemArray);
        if (array.Value.GetCount(out uint count) < 0)
        {
            return [];
        }

        var paths = new List<string>((int)count);
        for (uint i = 0; i < count; i++)
        {
            if (array.Value.GetItemAt(i, out nint itemPointer) < 0 || itemPointer == 0)
            {
                continue;
            }

            using var item = ComObjectScope<IShellItem>.Attach(itemPointer);
            if (item.Value.GetDisplayName(ShellItemDisplayName.FileSystemPath, out nint name) >= 0 && name != 0)
            {
                try
                {
                    string? path = Marshal.PtrToStringUni(name);
                    if (!string.IsNullOrEmpty(path) && File.Exists(path))
                    {
                        paths.Add(path);
                    }
                }
                finally
                {
                    Marshal.FreeCoTaskMem(name);
                }
            }
        }

        return paths;
    }
}
