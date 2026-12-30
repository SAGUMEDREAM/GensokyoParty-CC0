# SPDX-License-Identifier: CC0-1.0
# Native window capture for inspection; does not alter the open model/recovery state.
Add-Type -AssemblyName System.Drawing
Add-Type -TypeDefinition @'
using System; using System.Runtime.InteropServices;
public static class BBWindowCapture {
[StructLayout(LayoutKind.Sequential)] public struct Rect { public int Left, Top, Right, Bottom; }
[DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out Rect r);
[DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h, IntPtr dc, uint flags);
}
'@
$proc=Get-Process Blockbench | Where-Object MainWindowHandle -ne 0 | Select-Object -First 1
if (-not $proc) { throw 'Blockbench has no window' }
$rect=New-Object BBWindowCapture+Rect
[void][BBWindowCapture]::GetWindowRect($proc.MainWindowHandle,[ref]$rect)
$bmp=New-Object System.Drawing.Bitmap (($rect.Right-$rect.Left),($rect.Bottom-$rect.Top))
$g=[System.Drawing.Graphics]::FromImage($bmp)
$dc=$g.GetHdc()
try {
    $ok=[BBWindowCapture]::PrintWindow($proc.MainWindowHandle,$dc,2)
    $g.ReleaseHdc($dc)
    $bmp.Save((Join-Path $PSScriptRoot '../../planning/evidence/P-ART-01/blockbench-native.png'))
} finally { $g.Dispose(); $bmp.Dispose() }
[pscustomobject]@{pid=$proc.Id;title=$proc.MainWindowTitle;captured=$ok}|ConvertTo-Json
