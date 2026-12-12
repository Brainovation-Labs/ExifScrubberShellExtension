<#
.SYNOPSIS
    Registers or unregisters the Windows 11 sparse package for the current user.
.DESCRIPTION
    Installed next to the binaries and run by the MSI (as the installing user). It can also be run
    by hand from the install folder, e.g. to repair the context menu:
        powershell -ExecutionPolicy Bypass -File Register-ContextMenu.ps1 -Action Register
#>
[CmdletBinding()]
param(
    [ValidateSet('Register', 'Unregister')]
    [string]$Action = 'Register'
)

$ErrorActionPreference = 'Stop'
$packageName = 'ExifScrubber.ContextMenu'
$installDir = Split-Path -Parent $MyInvocation.MyCommand.Path

# Always start from a clean state so repairs and same-version reinstalls succeed.
Get-AppxPackage -Name $packageName | Remove-AppxPackage

if ($Action -eq 'Register') {
    Add-AppxPackage -Path (Join-Path $installDir 'ExifScrubber.ContextMenu.msix') -ExternalLocation $installDir
}
