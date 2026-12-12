<#
.SYNOPSIS
    Regenerates the application icon (.ico) and the sparse package logos (.png).
    Run with Windows PowerShell 5.1 or PowerShell 7 on Windows. Output is committed to the repo,
    so this only needs to run when the artwork changes.
#>
[CmdletBinding()]
param([string]$RepoRoot)

Add-Type -AssemblyName System.Drawing
$ErrorActionPreference = 'Stop'
if (-not $RepoRoot) { $RepoRoot = Split-Path (Split-Path $MyInvocation.MyCommand.Path -Parent) -Parent }

function New-LogoBitmap([int]$size) {
    $bmp = New-Object System.Drawing.Bitmap $size, $size, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'
    $g.Clear([System.Drawing.Color]::Transparent)
    $s = $size / 32.0

    # Photo frame
    $frame = New-Object System.Drawing.Drawing2D.GraphicsPath
    $r = 4 * $s; $x = 2 * $s; $y = 5 * $s; $w = 28 * $s; $h = 22 * $s
    $frame.AddArc($x, $y, $r, $r, 180, 90); $frame.AddArc($x + $w - $r, $y, $r, $r, 270, 90)
    $frame.AddArc($x + $w - $r, $y + $h - $r, $r, $r, 0, 90); $frame.AddArc($x, $y + $h - $r, $r, $r, 90, 90)
    $frame.CloseFigure()
    $g.FillPath((New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, 0, 103, 192))), $frame)

    # Mountains and sun
    $white = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::White)
    $g.FillPolygon($white, [System.Drawing.PointF[]]@(
        (New-Object System.Drawing.PointF (5 * $s), (24 * $s)),
        (New-Object System.Drawing.PointF (12 * $s), (14 * $s)),
        (New-Object System.Drawing.PointF (17 * $s), (20 * $s)),
        (New-Object System.Drawing.PointF (20 * $s), (17 * $s)),
        (New-Object System.Drawing.PointF (27 * $s), (24 * $s))))
    $g.FillEllipse($white, 21 * $s, 8 * $s, 4 * $s, 4 * $s)

    # Red "remove" badge
    $g.FillEllipse((New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, 196, 43, 28))), 17 * $s, 15 * $s, 15 * $s, 15 * $s)
    $pen = New-Object System.Drawing.Pen ([System.Drawing.Color]::White), ([Math]::Max(1.0, 2.2 * $s))
    $g.DrawLine($pen, 21 * $s, 22.5 * $s, 28 * $s, 22.5 * $s)
    $g.Dispose()
    return $bmp
}

function Get-PngBytes([System.Drawing.Bitmap]$bmp) {
    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    return , $ms.ToArray()
}

# Multi-resolution .ico with PNG-compressed images.
$sizes = 16, 20, 24, 32, 48, 64, 256
$images = foreach ($size in $sizes) { $b = New-LogoBitmap $size; , (Get-PngBytes $b); $b.Dispose() }
$ico = New-Object System.IO.MemoryStream
$bw = New-Object System.IO.BinaryWriter $ico
$bw.Write([uint16]0); $bw.Write([uint16]1); $bw.Write([uint16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $dim = if ($sizes[$i] -ge 256) { 0 } else { $sizes[$i] }
    $bw.Write([byte]$dim); $bw.Write([byte]$dim); $bw.Write([byte]0); $bw.Write([byte]0)
    $bw.Write([uint16]1); $bw.Write([uint16]32); $bw.Write([uint32]$images[$i].Length); $bw.Write([uint32]$offset)
    $offset += $images[$i].Length
}
foreach ($img in $images) { $bw.Write($img) }
$bw.Flush()
[System.IO.File]::WriteAllBytes((Join-Path $RepoRoot 'assets\ExifScrubber.ico'), $ico.ToArray())

# Sparse package logos.
$assetDir = Join-Path $RepoRoot 'packaging\ExifScrubber.SparsePackage\Assets'
New-Item -ItemType Directory -Force $assetDir | Out-Null
foreach ($logo in @(@{ Name = 'Square44x44Logo.png'; Size = 44 }, @{ Name = 'Square150x150Logo.png'; Size = 150 }, @{ Name = 'StoreLogo.png'; Size = 50 })) {
    $b = New-LogoBitmap $logo.Size
    $b.Save((Join-Path $assetDir $logo.Name), [System.Drawing.Imaging.ImageFormat]::Png)
    $b.Dispose()
}
Write-Host "Assets written."
