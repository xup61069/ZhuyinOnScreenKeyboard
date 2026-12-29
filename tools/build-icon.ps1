$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$assetDirectory = Join-Path (Split-Path $PSScriptRoot -Parent) 'assets'
[System.IO.Directory]::CreateDirectory($assetDirectory) | Out-Null
$frames = [System.Collections.Generic.List[byte[]]]::new()
$sizes = @(16, 24, 32, 48, 64, 256)
foreach ($size in $sizes) {
    $bitmap = [System.Drawing.Bitmap]::new($size, $size)
    $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
    $graphics.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $graphics.ScaleTransform($size / 32.0, $size / 32.0)
    $body = [System.Drawing.SolidBrush]::new([System.Drawing.Color]::FromArgb(255, 42, 42, 45))
    $ink = [System.Drawing.SolidBrush]::new([System.Drawing.Color]::FromArgb(255, 239, 239, 241))
    $border = [System.Drawing.Pen]::new([System.Drawing.Color]::FromArgb(255, 190, 190, 198), 1.2)
    $stream = [System.IO.MemoryStream]::new()
    try {
        $graphics.Clear([System.Drawing.Color]::Transparent)
        $graphics.FillRectangle($body, 1, 5, 30, 22)
        $graphics.DrawRectangle($border, 1.5, 5.5, 29, 21)
        for ($row = 0; $row -lt 3; $row++) {
            for ($column = 0; $column -lt 6; $column++) {
                $graphics.FillRectangle($ink, [float](4 + $column * 4.2), [float](9 + $row * 4.2), 2.6, 2.6)
            }
        }
        $graphics.FillRectangle($ink, 9, 22, 14, 2)
        $bitmap.Save($stream, [System.Drawing.Imaging.ImageFormat]::Png)
        $frames.Add($stream.ToArray())
    } finally { $stream.Dispose(); $border.Dispose(); $ink.Dispose(); $body.Dispose(); $graphics.Dispose(); $bitmap.Dispose() }
}
$output = [System.IO.File]::Create((Join-Path $assetDirectory 'keyboard.ico'))
$writer = [System.IO.BinaryWriter]::new($output)
try {
    $writer.Write([uint16]0); $writer.Write([uint16]1); $writer.Write([uint16]$sizes.Count)
    $offset = 6 + 16 * $sizes.Count
    for ($index = 0; $index -lt $sizes.Count; $index++) {
        $dimension = if ($sizes[$index] -eq 256) { 0 } else { $sizes[$index] }
        $writer.Write([byte]$dimension); $writer.Write([byte]$dimension)
        $writer.Write([byte]0); $writer.Write([byte]0); $writer.Write([uint16]1); $writer.Write([uint16]32)
        $writer.Write([uint32]$frames[$index].Length); $writer.Write([uint32]$offset)
        $offset += $frames[$index].Length
    }
    foreach ($frame in $frames) { $writer.Write([byte[]]$frame) }
} finally { $writer.Dispose() }
