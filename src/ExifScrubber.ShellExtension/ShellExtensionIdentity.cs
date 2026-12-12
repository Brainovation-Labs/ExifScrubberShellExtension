namespace ExifScrubber.ShellExtension;

/// <summary>
/// Identifiers shared with the installer (registry keys) and the sparse package manifest.
/// Changing them requires updating installer/ExifScrubber.Installer/Package.wxs and
/// packaging/ExifScrubber.SparsePackage/AppxManifest.xml.
/// </summary>
internal static class ShellExtensionIdentity
{
    /// <summary>CLSID of the <see cref="Commands.RemoveMetadataCommand"/> COM class.</summary>
    public static readonly Guid CommandClsid = new("2585785B-B0AD-471F-82EE-D755CFDB59F3");

    /// <summary>Canonical verb name returned by IExplorerCommand.GetCanonicalName.</summary>
    public static readonly Guid CanonicalVerb = new("61DA3AC3-AA47-4C4F-A92D-B7E7FBD648EE");

    /// <summary>Icon file shipped next to the DLL.</summary>
    public const string IconFileName = "ExifScrubber.ico";
}
