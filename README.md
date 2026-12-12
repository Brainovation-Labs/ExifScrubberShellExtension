# EXIF Scrubber

EXIF Scrubber is an Explorer context menu extension for Windows 10 and Windows 11. When you right-click an image that contains EXIF, IPTC or XMP metadata, it adds a "Remove EXIF/IPTC/XMP Metadata" command. The command asks for confirmation (No is the default) and, if you answer Yes, rewrites the file without that metadata. Files without metadata don't get the command at all, so it stays out of the menu when there is nothing to do.

On Windows 11 the command sits on the new top-level context menu rather than under "Show more options". On Windows 10 it appears on the standard menu.

Everything is written in C# and compiled with Native AOT, so the target machine doesn't need a .NET runtime. The shell extension is a native DLL that exports `DllGetClassObject` and `DllCanUnloadNow` like any C++ COM server.

## What gets removed

| Format | Extensions | Removed |
| --- | --- | --- |
| JPEG | `.jpg .jpeg .jpe .jfif` | The EXIF APP1 segment (including GPS and the embedded thumbnail), XMP and extended XMP APP1 segments, and the IPTC, EXIF and XMP resources inside the Photoshop APP13 segment. Everything from the first scan onward is copied byte for byte, so the image is never re-encoded. |
| PNG | `.png` | `eXIf` chunks, the XMP `iTXt` chunk, and the "Raw profile type" text chunks that carry EXIF, IPTC, XMP or 8BIM data. |
| WebP | `.webp` | The `EXIF` and `XMP ` chunks. The VP8X flags and the RIFF size are updated to match. |
| TIFF | `.tif .tiff` | The EXIF, GPS and Interoperability sub-IFDs, the IPTC (33723) and XMP (700) tags, the IPTC/EXIF/XMP Photoshop resources, and the descriptive EXIF tags (Make, Model, Artist, Copyright, DateTime, Software and the Windows XP* tags). Image data is never moved; the bytes that held metadata are overwritten with zeros. |

I treat "reset to default" as removing the metadata blocks entirely, since that is the state of a file that never had them. Data that isn't EXIF, IPTC or XMP stays where it is, including ICC colour profiles, the JFIF header, Photoshop resolution resources and ordinary PNG comments.

The file is never modified in place. The new image is written to a temporary file in the same folder, flushed to disk and swapped in with `ReplaceFile`, which keeps the original file's ACLs, attributes and creation time. After the swap the file is probed again to confirm the metadata is gone. If any step fails, the original is left alone and a message box lists the files that couldn't be processed and why.

## Solution layout

```
ExifScrubberShellExtension.sln
  src/ExifScrubber.Core                  Format parsers and the removal workflow (AOT-compatible library)
  src/ExifScrubber.ShellExtension        Native AOT in-process COM server (IExplorerCommand)
  src/ExifScrubber.Cli                   exifscrub.exe, also the executable the sparse package declares
  tests/ExifScrubber.Core.Tests          xUnit tests
  packaging/ExifScrubber.SparsePackage   Publishes the native binaries and builds and signs the Windows 11 package
  installer/ExifScrubber.Installer       WiX 6 per-user MSI
  assets/                                    Application icon
  tools/                                     Icon generator and development certificate script
```

## Design

Each image format is a strategy behind `IImageFormatHandler`. `ImageFormatHandler` is a template-method base class that validates and rewinds the streams so the concrete handlers only deal with their own container format. `ImageFormatRegistry` sniffs the file signature to pick a handler, so adding a format means writing one handler and registering it.

`MetadataRemover` is the facade the rest of the code talks to. It resolves the handler, runs detection, hands the rewrite to `IFileRewriter` and verifies the result. `RemoveMetadataWorkflow` holds the use case itself (decide whether to offer the command, confirm, process, report failures) and depends only on `IMetadataRemover` and `IUserInteraction`. That is what lets the same workflow run behind Explorer and behind the command line, and it is how the tests exercise it with fakes.

On the shell side, `RemoveMetadataCommand` adapts `IExplorerCommand` to the workflow, `ClassFactory` is a generic COM class factory, and `CompositionRoot` is the only place the object graph is assembled. The COM interop uses the .NET source generators (`[GeneratedComInterface]`, `[GeneratedComClass]` and `StrategyBasedComWrappers`) because the built-in runtime COM marshalling isn't available under Native AOT. Every entry point catches its own exceptions and returns an HRESULT, so nothing can unwind into Explorer. File I/O runs on a worker thread after the confirmation, so a large TIFF doesn't freeze the Explorer window.

## How the menu is registered

Windows 11 (build 22000 and later) only puts a command on the top-level menu if the handler has package identity. The installer registers a sparse package (a package with an external location) for the current user. Its manifest declares a `windows.fileExplorerContextMenus` verb for each supported extension and a `windows.comServer` class that points at the DLL in the install folder. The package holds only the manifest and logos; the binaries stay in the install folder. On Windows 11 the installer doesn't write a classic registry verb, so the command doesn't appear twice when you open "Show more options".

On Windows 10 the installer writes a verb under `HKCU\Software\Classes\SystemFileAssociations\<ext>\shell` for each extension, with `ExplorerCommandHandler` set to the extension's CLSID.

Both paths use the same COM class, CLSID `2585785B-B0AD-471F-82EE-D755CFDB59F3`.

## Building

You'll need:

- the .NET 10 SDK,
- Visual Studio 2022 or 2026, or the Build Tools, with the "Desktop development with C++" workload (Native AOT links with the MSVC linker),
- the Windows 11 SDK (for `makeappx.exe` and `signtool.exe`),
- the HeatWave extension from FireGiant if you want to open the `.wixproj` inside Visual Studio. Command line builds don't need it.

Windows 11 won't register the context menu package unless it is signed by a certificate the PC trusts. For development I use a self-signed certificate. Create and trust it once, from an elevated PowerShell:

```powershell
powershell -ExecutionPolicy Bypass -File tools\New-DevCertificate.ps1 -Scope LocalMachine
```

Then build the solution:

```powershell
dotnet build ExifScrubberShellExtension.sln -c Release
```

The MSI ends up in `installer\ExifScrubber.Installer\bin\Release\ExifScrubber-1.0.0-x64.msi`, and the native binaries are staged in `artifacts\staging\Release`.

To run the tests:

```powershell
dotnet test tests\ExifScrubber.Core.Tests
```

If the Native AOT publish step fails with "'vswhere.exe' is not recognized", add `%ProgramFiles(x86)%\Microsoft Visual Studio\Installer` to `PATH`, or build from a Developer PowerShell.

## Installing

Run the MSI. It installs per user into `%LOCALAPPDATA%\Programs\EXIF Scrubber` and doesn't need administrator rights. Uninstall it from Settings, Apps. Explorer keeps shell extensions loaded, so an uninstall or upgrade may ask you to close Explorer, or may need a sign-out before the DLL can be replaced.

The command line tool is installed alongside the extension:

```powershell
exifscrub --probe photo.jpg     # report which metadata the file contains
exifscrub photo.jpg other.png   # confirm, then remove it
exifscrub --yes *.jpg           # remove without asking
```

## Signing for distribution

The build signs the sparse package with the certificate named by the `SigningCertificateSubject` property. It defaults to the development certificate, `CN=EXIF Scrubber Dev`. The package's `Publisher` has to match the certificate's subject exactly, so for a real certificate pass both:

```powershell
dotnet build -c Release -p:SigningCertificateSubject="Contoso" -p:PackagePublisher="CN=Contoso, O=Contoso, C=US"
```

Add `-p:SigningTimestampUrl=http://timestamp.digicert.com` (or your CA's timestamp server) so the signature outlives the certificate. The development certificate is only trusted on machines where `New-DevCertificate.ps1` was run, and anything signed with its key is trusted there, so don't ship it. For a public release I would also sign the DLL, the EXE and the MSI. To remove the development certificate from a machine:

```powershell
powershell -ExecutionPolicy Bypass -File tools\New-DevCertificate.ps1 -Scope LocalMachine -Remove
```

The installer is x64 only. An ARM64 build needs `RuntimeIdentifier=win-arm64` and an ARM64 MSI.

## Known limitations

- Removing EXIF removes the Orientation tag along with everything else. Photos that relied on it to display upright will show in the orientation the sensor stored them.
- In multi-picture JPEGs (MPO), only the primary image is cleaned. Everything after it is copied as is.
- HEIC, AVIF, camera RAW formats and BigTIFF aren't supported, and the command doesn't appear for them.
- For large selections, only the first 32 files are probed when Explorer asks whether to show the command. If none of those have metadata but there are more files selected, the command is shown anyway.
- I've tested the Windows 11 path on Windows 11. I haven't run the Windows 10 registry path on a Windows 10 machine yet.
