using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;

namespace ExifScrubber.ShellExtension.Interop;

// Source-generated COM definitions (trim and Native AOT safe). Methods must stay in vtable order.

[GeneratedComInterface]
[Guid("00000001-0000-0000-C000-000000000046")]
internal partial interface IClassFactory
{
    [PreserveSig]
    int CreateInstance(nint pUnkOuter, in Guid riid, out nint ppvObject);

    [PreserveSig]
    int LockServer([MarshalAs(UnmanagedType.Bool)] bool fLock);
}

/// <summary>Explorer command used by both the Windows 11 menu and registry verbs (ExplorerCommandHandler).</summary>
[GeneratedComInterface]
[Guid("A08CE4D0-FA25-44AB-B57C-C7B1C323E0B9")]
internal partial interface IExplorerCommand
{
    [PreserveSig]
    int GetTitle(nint psiItemArray, out nint ppszName);

    [PreserveSig]
    int GetIcon(nint psiItemArray, out nint ppszIcon);

    [PreserveSig]
    int GetToolTip(nint psiItemArray, out nint ppszInfotip);

    [PreserveSig]
    int GetCanonicalName(out Guid pguidCommandName);

    [PreserveSig]
    int GetState(nint psiItemArray, [MarshalAs(UnmanagedType.Bool)] bool fOkToBeSlow, out ExplorerCommandState pCmdState);

    [PreserveSig]
    int Invoke(nint psiItemArray, nint pbc);

    [PreserveSig]
    int GetFlags(out ExplorerCommandFlags pFlags);

    [PreserveSig]
    int EnumSubCommands(out nint ppEnum);
}

[GeneratedComInterface]
[Guid("B63EA76D-1F85-456F-A19C-48159EFA858B")]
internal partial interface IShellItemArray
{
    [PreserveSig]
    int BindToHandler(nint pbc, in Guid bhid, in Guid riid, out nint ppvOut);

    [PreserveSig]
    int GetPropertyStore(int flags, in Guid riid, out nint ppv);

    [PreserveSig]
    int GetPropertyDescriptionList(nint keyType, in Guid riid, out nint ppv);

    [PreserveSig]
    int GetAttributes(int attribFlags, uint sfgaoMask, out uint psfgaoAttribs);

    [PreserveSig]
    int GetCount(out uint pdwNumItems);

    [PreserveSig]
    int GetItemAt(uint dwIndex, out nint ppsi);

    [PreserveSig]
    int EnumItems(out nint ppenumShellItems);
}

[GeneratedComInterface]
[Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE")]
internal partial interface IShellItem
{
    [PreserveSig]
    int BindToHandler(nint pbc, in Guid bhid, in Guid riid, out nint ppv);

    [PreserveSig]
    int GetParent(out nint ppsi);

    [PreserveSig]
    int GetDisplayName(ShellItemDisplayName sigdnName, out nint ppszName);

    [PreserveSig]
    int GetAttributes(uint sfgaoMask, out uint psfgaoAttribs);

    [PreserveSig]
    int Compare(nint psi, uint hint, out int piOrder);
}

internal enum ExplorerCommandState : uint
{
    Enabled = 0x0,
    Disabled = 0x1,
    Hidden = 0x2,
}

[Flags]
internal enum ExplorerCommandFlags : uint
{
    Default = 0x0,
}

internal enum ShellItemDisplayName : uint
{
    FileSystemPath = 0x80058000,
}
