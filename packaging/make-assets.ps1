# Tạo ảnh logo MSIX từ app.ico của LockWin.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$icoPath = Join-Path $root '..\LockWin\app.ico'
$assets = Join-Path $root 'Assets'
New-Item -ItemType Directory -Force -Path $assets | Out-Null

# Lấy frame lớn nhất trong .ico (hỗ trợ cả frame BMP và PNG).
$bytes = [IO.File]::ReadAllBytes($icoPath)
$count = [BitConverter]::ToUInt16($bytes, 4)
$best = $null
for ($i = 0; $i -lt $count; $i++) {
    $off = 6 + 16 * $i
    $w = $bytes[$off]; if ($w -eq 0) { $w = 256 }
    $size = [BitConverter]::ToUInt32($bytes, $off + 8)
    $dataOff = [BitConverter]::ToUInt32($bytes, $off + 12)
    if ($best -eq $null -or $w -gt $best.W) {
        $best = @{ W = $w; Size = $size; Offset = $dataOff }
    }
}

$isPng = $bytes[$best.Offset] -eq 0x89 -and $bytes[$best.Offset + 1] -eq 0x50
if ($isPng) {
    $ms = New-Object System.IO.MemoryStream(,$bytes[$best.Offset..($best.Offset + $best.Size - 1)])
    $source = [System.Drawing.Image]::FromStream($ms)
} else {
    $icon = New-Object System.Drawing.Icon($icoPath, $best.W, $best.W)
    $source = $icon.ToBitmap()
}
Write-Host ("source frame: " + $best.W + "px png=" + $isPng)

$bg = [System.Drawing.Color]::FromArgb(15, 23, 42)   # #0F172A
$sizes = @(
    @{ Name = 'StoreLogo.png';         W = 50;  H = 50;  Pad = 0.06 },
    @{ Name = 'Square44x44Logo.png';   W = 44;  H = 44;  Pad = 0.04 },
    @{ Name = 'Square150x150Logo.png'; W = 150; H = 150; Pad = 0.14 },
    @{ Name = 'Wide310x150Logo.png';   W = 310; H = 150; Pad = 0.14 },
    @{ Name = 'Square310x310Logo.png'; W = 310; H = 310; Pad = 0.18 },
    @{ Name = 'SplashScreen.png';     W = 620; H = 300; Pad = 0.24 }
)

foreach ($s in $sizes) {
    $bmp = New-Object System.Drawing.Bitmap($s.W, $s.H)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::HighQuality
    $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.Clear($bg)

    $pad = [int]([Math]::Min($s.W, $s.H) * $s.Pad)
    $side = [Math]::Min($s.W, $s.H) - 2 * $pad
    if ($side -gt 0) {
        $x = [int](($s.W - $side) / 2)
        $y = [int](($s.H - $side) / 2)
        $g.DrawImage($source, $x, $y, $side, $side)
    }

    $g.Dispose()
    $bmp.Save((Join-Path $assets $s.Name), [System.Drawing.Imaging.ImageFormat]::Png)
    $bmp.Dispose()
    Write-Host ("created " + $s.Name)
}

$source.Dispose()
