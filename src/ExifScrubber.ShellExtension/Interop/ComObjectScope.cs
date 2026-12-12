using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;

namespace ExifScrubber.ShellExtension.Interop;

/// <summary>
/// Wraps a native COM pointer in a source-generated RCW and releases it deterministically,
/// instead of leaving the reference to Explorer objects to the garbage collector.
/// </summary>
internal sealed class ComObjectScope<T> : IDisposable
    where T : class
{
    private readonly ComObject _comObject;

    private ComObjectScope(ComObject comObject)
    {
        _comObject = comObject;
        Value = (T)(object)comObject;
    }

    public T Value { get; }

    /// <summary>Wraps a pointer the caller does not own (e.g. a method argument).</summary>
    public static ComObjectScope<T> Borrow(nint pointer) =>
        new((ComObject)ComServer.ComWrappersProvider.Instance.GetOrCreateObjectForComInstance(pointer, CreateObjectFlags.UniqueInstance));

    /// <summary>Wraps a pointer the caller owns (e.g. an out parameter) and takes over its reference.</summary>
    public static ComObjectScope<T> Attach(nint pointer)
    {
        try
        {
            return Borrow(pointer);
        }
        finally
        {
            Marshal.Release(pointer);
        }
    }

    public void Dispose() => _comObject.FinalRelease();
}
