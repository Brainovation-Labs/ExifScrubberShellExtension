using System.Runtime.InteropServices.Marshalling;
using ExifScrubber.Core.Diagnostics;
using ExifScrubber.ShellExtension.Interop;

namespace ExifScrubber.ShellExtension.ComServer;

/// <summary>Generic COM class factory: creates instances through the supplied factory method.</summary>
[GeneratedComClass]
internal sealed partial class ClassFactory : IClassFactory {
  private readonly Func<object> _createInstance;

  public ClassFactory(Func<object> createInstance) => _createInstance = createInstance;

  public int CreateInstance(nint pUnkOuter, in Guid riid, out nint ppvObject) {
    ppvObject = 0;
    if (pUnkOuter != 0) {
      return HResults.CLASS_E_NOAGGREGATION;
    }

    try {
      return ComWrappersProvider.QueryInterface(_createInstance(), in riid, out ppvObject);
#pragma warning disable CA1031 // Exceptions must never cross into Explorer.
    } catch (Exception ex) {
#pragma warning restore CA1031
      CompositionRoot.CreateLogger().Error($"IClassFactory.CreateInstance failed.", ex);
      return ex.HResult < 0 ? ex.HResult : HResults.E_FAIL;
    }
  }

  // A Native AOT module can never be unloaded, so there is nothing to lock.
  public int LockServer(bool fLock) => HResults.S_OK;
}
