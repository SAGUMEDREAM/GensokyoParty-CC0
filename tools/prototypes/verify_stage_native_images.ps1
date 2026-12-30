# SPDX-License-Identifier: CC0-1.0
param([Parameter(Mandatory = $true)][string]$Folder)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$gpImages = @()
foreach ($gpSize in @('1280x720', '1920x1080')) {
    $gpFile = Join-Path $Folder ('same-state-' + $gpSize + '.png')
    $gpBitmap = [Drawing.Bitmap]::new([IO.Path]::GetFullPath($gpFile))
    try {
        $gpLit = 0
        $gpSamples = 0
        $gpColors = [Collections.Generic.HashSet[int]]::new()
        for ($gpY = 0; $gpY -lt $gpBitmap.Height; $gpY += 16) {
            for ($gpX = 0; $gpX -lt $gpBitmap.Width; $gpX += 16) {
                $gpPixel = $gpBitmap.GetPixel($gpX, $gpY)
                if ([Math]::Max($gpPixel.R, [Math]::Max($gpPixel.G, $gpPixel.B)) -gt 20) { $gpLit++ }
                [void]$gpColors.Add($gpPixel.ToArgb())
                $gpSamples++
            }
        }
        $gpFraction = $gpLit / $gpSamples
        if (($gpBitmap.Width.ToString() + 'x' + $gpBitmap.Height) -ne $gpSize -or $gpFraction -lt 0.2 -or $gpColors.Count -lt 100) {
            throw ('Blank or wrong-size native image: ' + $gpFile)
        }
        $gpImages += [pscustomobject]@{ file = $gpFile; width = $gpBitmap.Width; height = $gpBitmap.Height; nonDarkFraction = $gpFraction; sampledColors = $gpColors.Count; result = 'PASS' }
    } finally { $gpBitmap.Dispose() }
}
[pscustomobject]@{ result = 'PASS'; images = $gpImages } | ConvertTo-Json -Depth 4 -Compress
