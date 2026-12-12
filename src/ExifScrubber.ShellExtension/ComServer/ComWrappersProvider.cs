using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;

namespace ExifScrubber.ShellExtension.ComServer;

/// <summary>The single <see cref="ComWrappers"/> instance used for every COM object in this module.</summary>
internal static class ComWrappersProvider
{
    public static StrategyBasedComWrappers Instance { get; } = new();

    /// <summary>Exposes a managed object to native code as the interface <paramref name="riid"/>.</summary>
    public static int QueryInterface(object instance, in Guid riid, out nint ppv)
    {
        nint unknown = Instance.GetOrCreateComInterfaceForObject(instance, CreateComInterfaceFlags.None);
        try
        {
            return Marshal.QueryInterface(unknown, in riid, out ppv);
        }
        finally
        {
            Marshal.Release(unknown);
        }
    }
}
