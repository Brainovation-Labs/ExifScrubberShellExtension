<#
.SYNOPSIS
    Creates a self-signed code signing certificate for development builds of the sparse package
    and trusts it on this PC.
.DESCRIPTION
    Windows 11 only registers sparse packages that are signed by a trusted certificate. This script:
      1. creates "CN=EXIF Scrubber Dev" in Cert:\CurrentUser\My (with its private key), unless it exists;
      2. adds the public certificate to the Trusted People store (-Scope CurrentUser or LocalMachine).
    The build (packaging/ExifScrubber.SparsePackage) signs with this certificate by subject name.

    This is for development only. Anything signed with this key is trusted on this PC. Use a real code signing
    certificate for distribution and set the PackagePublisher / SigningCertificateSubject build properties.
.PARAMETER Scope
    Trusted People store to use. LocalMachine requires an elevated (administrator) PowerShell.
.PARAMETER Remove
    Deletes the certificate from the personal and Trusted People stores instead.
#>
[CmdletBinding()]
param(
    [ValidateSet('CurrentUser', 'LocalMachine')]
    [string]$Scope = 'CurrentUser',
    [switch]$Remove
)

$ErrorActionPreference = 'Stop'
$subject = 'CN=EXIF Scrubber Dev'
$trustStore = "Cert:\$Scope\TrustedPeople"

$existing = @(Get-ChildItem Cert:\CurrentUser\My | Where-Object Subject -eq $subject)

if ($Remove) {
    foreach ($cert in $existing) {
        Get-ChildItem $trustStore | Where-Object Thumbprint -eq $cert.Thumbprint | Remove-Item
        Remove-Item "Cert:\CurrentUser\My\$($cert.Thumbprint)" -DeleteKey
    }
    Write-Host "Removed $($existing.Count) certificate(s)."
    return
}

$cert = $existing | Sort-Object NotAfter -Descending | Select-Object -First 1
if (-not $cert) {
    $cert = New-SelfSignedCertificate -Type CodeSigningCert -Subject $subject `
        -CertStoreLocation Cert:\CurrentUser\My -KeyUsage DigitalSignature -KeyExportPolicy NonExportable `
        -NotAfter (Get-Date).AddYears(3) `
        -TextExtension @('2.5.29.19={text}false')   # basic constraints: not a CA
    Write-Host "Created $subject ($($cert.Thumbprint))."
}

if (-not (Get-ChildItem $trustStore | Where-Object Thumbprint -eq $cert.Thumbprint)) {
    $store = New-Object System.Security.Cryptography.X509Certificates.X509Store 'TrustedPeople', $Scope
    $store.Open('ReadWrite')
    try {
        # Public part only; the private key stays in CurrentUser\My.
        $store.Add([System.Security.Cryptography.X509Certificates.X509Certificate2]::new($cert.RawData))
    }
    finally {
        $store.Close()
    }
    Write-Host "Trusted in $trustStore."
}

$cert | Select-Object Subject, Thumbprint, NotAfter
