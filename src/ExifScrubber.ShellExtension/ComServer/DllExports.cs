using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using ExifScrubber.ShellExtension.Interop;

namespace ExifScrubber.ShellExtension.ComServer;

/// <summary>The native entry points Explorer (via COM) calls on an in-process server.</summary>
internal static unsafe class DllExports
{
    [UnmanagedCallersOnly(EntryPoint = "DllGetClassObject")]
    private static int DllGetClassObject(Guid* rclsid, Guid* riid, nint* ppv)
    {
        if (ppv == null || rclsid == null || riid == null)
        {
            return HResults.E_POINTER;
        }

        *ppv = 0;
        try
        {
            if (*rclsid != ShellExtensionIdentity.CommandClsid)
            {
                return HResults.CLASS_E_CLASSNOTAVAILABLE;
            }

            var factory = new ClassFactory(CompositionRoot.CreateExplorerCommand);
            return ComWrappersProvider.QueryInterface(factory, in *riid, out *ppv);
        }
#pragma warning disable CA1031 // Exceptions must never cross into Explorer.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            return ex.HResult < 0 ? ex.HResult : HResults.E_FAIL;
        }
    }

    /// <summary>Native AOT code cannot be unloaded, so the module always stays loaded.</summary>
    [UnmanagedCallersOnly(EntryPoint = "DllCanUnloadNow")]
    private static int DllCanUnloadNow() => HResults.S_FALSE;

    /// <summary>An address inside this module, used to locate the DLL on disk.</summary>
    internal static nint ModuleAnchor => (nint)(delegate* unmanaged<int>)&DllCanUnloadNow;
}
