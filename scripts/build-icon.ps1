param(
    [string]$OutDir = "$PSScriptRoot\..\branding"
)

Add-Type -AssemblyName System.Drawing
New-Item -ItemType Directory -Force -Path $OutDir | Out-Null

function New-WannMicBitmap {
    param([int]$Size)
    $bmp = New-Object System.Drawing.Bitmap($Size, $Size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.Clear([System.Drawing.Color]::Transparent)

    [float]$s = $Size
    [float]$pad = $s * 0.06
    $rect = New-Object System.Drawing.RectangleF($pad, $pad, [float]($s - 2.0 * $pad), [float]($s - 2.0 * $pad))
    [float]$radius = $s * 0.24

    # Rounded square background with rich studio gradient
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    [float]$d = $radius * 2.0
    $path.AddArc($rect.X, $rect.Y, $d, $d, 180.0, 90.0)
    $path.AddArc([float]($rect.Right - $d), $rect.Y, $d, $d, 270.0, 90.0)
    $path.AddArc([float]($rect.Right - $d), [float]($rect.Bottom - $d), $d, $d, 0.0, 90.0)
    $path.AddArc($rect.X, [float]($rect.Bottom - $d), $d, $d, 90.0, 90.0)
    $path.CloseFigure()

    $bgBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
        (New-Object System.Drawing.PointF([float]0, [float]0)),
        (New-Object System.Drawing.PointF($s, $s)),
        [System.Drawing.Color]::FromArgb(255, 22, 26, 42),
        [System.Drawing.Color]::FromArgb(255, 11, 14, 24)
    )
    $g.FillPath($bgBrush, $path)

    # Subtle glowing ring border
    $borderPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(140, 56, 189, 248), [float]([Math]::Max(1.2, $s * 0.03)))
    $g.DrawPath($borderPen, $path)

    # Audio wave arcs on left and right
    $wavePen1 = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(190, 56, 189, 248), [float]([Math]::Max(1.4, $s * 0.042)))
    $wavePen1.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
    $wavePen1.EndCap = [System.Drawing.Drawing2D.LineCap]::Round

    $wavePen2 = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(120, 168, 85, 247), [float]([Math]::Max(1.2, $s * 0.034)))
    $wavePen2.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
    $wavePen2.EndCap = [System.Drawing.Drawing2D.LineCap]::Round

    [float]$cx = $s * 0.50
    [float]$cy = $s * 0.42
    [float]$r1 = $s * 0.25
    [float]$r2 = $s * 0.34
    $g.DrawArc($wavePen1, [float]($cx - $r1), [float]($cy - $r1), [float]($r1 * 2), [float]($r1 * 2), -38.0, 76.0)
    $g.DrawArc($wavePen1, [float]($cx - $r1), [float]($cy - $r1), [float]($r1 * 2), [float]($r1 * 2), 142.0, 76.0)
    $g.DrawArc($wavePen2, [float]($cx - $r2), [float]($cy - $r2), [float]($r2 * 2), [float]($r2 * 2), -32.0, 64.0)
    $g.DrawArc($wavePen2, [float]($cx - $r2), [float]($cy - $r2), [float]($r2 * 2), [float]($r2 * 2), 148.0, 64.0)

    # Studio condenser mic capsule
    [float]$capW = $s * 0.24
    [float]$capH = $s * 0.38
    [float]$capX = $cx - ($capW / 2.0)
    [float]$capY = $s * 0.19
    $capPath = New-Object System.Drawing.Drawing2D.GraphicsPath
    $capPath.AddArc($capX, $capY, $capW, $capW, 180.0, 180.0)
    $capPath.AddArc($capX, [float]($capY + $capH - $capW), $capW, $capW, 0.0, 180.0)
    $capPath.CloseFigure()

    $capBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
        (New-Object System.Drawing.PointF($capX, $capY)),
        (New-Object System.Drawing.PointF([float]($capX + $capW), [float]($capY + $capH))),
        [System.Drawing.Color]::FromArgb(255, 56, 189, 248),
        [System.Drawing.Color]::FromArgb(255, 168, 85, 247)
    )
    $g.FillPath($capBrush, $capPath)

    # Mic cradle U-arc and stand
    $standPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(245, 241, 245, 249), [float]([Math]::Max(1.6, $s * 0.055)))
    $standPen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
    $standPen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round

    [float]$cradleR = $s * 0.195
    [float]$cradleY = $s * 0.44
    $g.DrawArc($standPen, [float]($cx - $cradleR), [float]($cradleY - $cradleR), [float]($cradleR * 2), [float]($cradleR * 2), 15.0, 150.0)

    [float]$stemTop = $cradleY + $cradleR
    [float]$stemBot = $s * 0.78
    $g.DrawLine($standPen, $cx, $stemTop, $cx, $stemBot)
    $g.DrawLine($standPen, [float]($cx - $s * 0.13), $stemBot, [float]($cx + $s * 0.13), $stemBot)

    $bgBrush.Dispose(); $borderPen.Dispose(); $wavePen1.Dispose(); $wavePen2.Dispose()
    $capBrush.Dispose(); $capPath.Dispose(); $standPen.Dispose(); $path.Dispose(); $g.Dispose()
    return $bmp
}

# Save 256px PNG
$png256 = New-WannMicBitmap -Size 256
$pngPath = Join-Path $OutDir "WannMic.png"
$png256.Save($pngPath, [System.Drawing.Imaging.ImageFormat]::Png)
$png256.Dispose()

# Build multi-resolution ICO with PNG payloads (16, 32, 48, 64, 128, 256)
$sizes = @(16, 32, 48, 64, 128, 256)
$images = @()
foreach ($sz in $sizes) {
    $b = New-WannMicBitmap -Size $sz
    $ms = New-Object System.IO.MemoryStream
    $b.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $images += ,@($sz, $ms.ToArray())
    $ms.Dispose()
    $b.Dispose()
}

$icoPath = Join-Path $OutDir "WannMic.ico"
$fs = [System.IO.File]::Create($icoPath)
$bw = New-Object System.IO.BinaryWriter($fs)
# ICONDIR header
$bw.Write([UInt16]0)
$bw.Write([UInt16]1)
$bw.Write([UInt16]$images.Count)

$offset = 6 + (16 * $images.Count)
foreach ($entry in $images) {
    $sz = $entry[0]
    $bytes = $entry[1]
    $dim = if ($sz -ge 256) { [byte]0 } else { [byte]$sz }
    $bw.Write($dim)
    $bw.Write($dim)
    $bw.Write([byte]0)
    $bw.Write([byte]0)
    $bw.Write([UInt16]1)
    $bw.Write([UInt16]32)
    $bw.Write([UInt32]$bytes.Length)
    $bw.Write([UInt32]$offset)
    $offset += $bytes.Length
}
foreach ($entry in $images) {
    $bw.Write([byte[]]$entry[1])
}
$bw.Close()
$fs.Close()
Write-Host "Generated $pngPath and $icoPath"
