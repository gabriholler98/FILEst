$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $PSScriptRoot
$assets = Join-Path $root 'docs/assets'
$native = Join-Path $root 'windows'
$executable = Join-Path $root 'FILEst.exe'
$icon = Join-Path $native 'FILEst.ico'
$archive = Join-Path $root 'docs/FILEst-Windows.zip'

Add-Type -AssemblyName System.Drawing
New-Item -ItemType Directory -Path $assets -Force | Out-Null

function New-FilestIcon([int] $Size, [string] $Path) {
    $bitmap = New-Object Drawing.Bitmap $Size, $Size
    $graphics = [Drawing.Graphics]::FromImage($bitmap)
    $paper = New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb(243, 250, 236))
    $shadow = New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb(167, 207, 172))
    $line = New-Object Drawing.Pen ([Drawing.Color]::FromArgb(22, 89, 64)), 14
    try {
        $graphics.SmoothingMode = [Drawing.Drawing2D.SmoothingMode]::AntiAlias
        $graphics.Clear([Drawing.Color]::FromArgb(22, 89, 64))
        $graphics.ScaleTransform($Size / 512.0, $Size / 512.0)
        $graphics.FillPolygon($shadow, [Drawing.Point[]]@([Drawing.Point]::new(148, 169), [Drawing.Point]::new(292, 151), [Drawing.Point]::new(318, 350), [Drawing.Point]::new(174, 370)))
        $graphics.FillPolygon($paper, [Drawing.Point[]]@([Drawing.Point]::new(196, 131), [Drawing.Point]::new(303, 131), [Drawing.Point]::new(361, 189), [Drawing.Point]::new(361, 351), [Drawing.Point]::new(196, 351)))
        $line.StartCap = $line.EndCap = [Drawing.Drawing2D.LineCap]::Round
        $line.LineJoin = [Drawing.Drawing2D.LineJoin]::Round
        $graphics.DrawLines($line, [Drawing.Point[]]@([Drawing.Point]::new(295, 145), [Drawing.Point]::new(295, 197), [Drawing.Point]::new(347, 197)))
        $graphics.DrawLine($line, 228, 244, 326, 244)
        $graphics.DrawLine($line, 228, 277, 326, 277)
        $graphics.DrawLine($line, 228, 310, 294, 310)
        $bitmap.Save($Path, [Drawing.Imaging.ImageFormat]::Png)
    } finally {
        $line.Dispose()
        $shadow.Dispose()
        $paper.Dispose()
        $graphics.Dispose()
        $bitmap.Dispose()
    }
}

New-FilestIcon 512 (Join-Path $assets 'icon-512.png')
New-FilestIcon 192 (Join-Path $assets 'icon-192.png')
New-FilestIcon 32 (Join-Path $native 'icon-32.png')

$png = [IO.File]::ReadAllBytes((Join-Path $native 'icon-32.png'))
$writer = New-Object IO.BinaryWriter ([IO.File]::Create($icon))
try {
    $writer.Write([UInt16]0)
    $writer.Write([UInt16]1)
    $writer.Write([UInt16]1)
    $writer.Write([Byte]32)
    $writer.Write([Byte]32)
    $writer.Write([UInt16]0)
    $writer.Write([UInt16]1)
    $writer.Write([UInt16]32)
    $writer.Write([UInt32]$png.Length)
    $writer.Write([UInt32]22)
    $writer.Write($png)
} finally {
    $writer.Dispose()
}

$compiler = Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319/csc.exe'
if (-not (Test-Path -LiteralPath $compiler)) {
    $compiler = Join-Path $env:WINDIR 'Microsoft.NET/Framework/v4.0.30319/csc.exe'
}
$sources = (Get-ChildItem -LiteralPath $native -Filter '*.cs' -File).FullName
$regular = Join-Path $native 'fonts/hind-regular.ttf'
$bold = Join-Path $native 'fonts/hind-bold.ttf'
$fontLicense = Join-Path $assets 'hind-OFL.txt'
& $compiler /nologo /target:winexe /platform:anycpu /optimize+ /codepage:65001 "/out:$executable" "/win32icon:$icon" "/resource:$regular,FILEst.Hind.Regular.ttf" "/resource:$bold,FILEst.Hind.Bold.ttf" "/resource:$fontLicense,FILEst.Hind.OFL.txt" /reference:System.Drawing.dll /reference:System.Windows.Forms.dll @sources
if ($LASTEXITCODE -ne 0) { throw 'La compilazione di FILEst per Windows è fallita.' }

Compress-Archive -LiteralPath $executable -DestinationPath $archive -Force
Write-Output $executable
Write-Output $archive
