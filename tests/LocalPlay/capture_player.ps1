param([Parameter(Mandatory=$true)][string]$Player,[Parameter(Mandatory=$true)][string]$Evidence)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class OwnedPlayerWindow {
 [StructLayout(LayoutKind.Sequential)] public struct Rect {public int Left,Top,Right,Bottom;}
 [StructLayout(LayoutKind.Sequential)] public struct Point {public int X,Y;}
 [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")] public static extern bool GetClientRect(IntPtr h,out Rect r);
 [DllImport("user32.dll")] public static extern bool ClientToScreen(IntPtr h,ref Point p);
 [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
}
'@
$playerPath=(Resolve-Path -LiteralPath $Player).Path
$evidencePath=[IO.Path]::GetFullPath($Evidence)
[IO.Directory]::CreateDirectory($evidencePath) | Out-Null
# This is the interactive game window left for the owner's playtest, not a background helper.
$process=Start-Process -FilePath $playerPath -ArgumentList '-screen-fullscreen','0','-screen-width','1600','-screen-height','900','-logFile',($evidencePath+'/windows-interactive.log') -WindowStyle Normal -PassThru
$deadline=(Get-Date).AddSeconds(15)
do {Start-Sleep -Milliseconds 250;$process.Refresh()} while(!$process.HasExited -and $process.MainWindowHandle -eq 0 -and (Get-Date) -lt $deadline)
Start-Sleep -Seconds 6
$process.Refresh();$handle=$process.MainWindowHandle
if($process.HasExited -or $handle -eq 0 -or [OwnedPlayerWindow]::IsIconic($handle) -or [OwnedPlayerWindow]::GetForegroundWindow() -ne $handle){throw 'Owned interactive Player is not foreground. No desktop image captured.'}
$rect=New-Object OwnedPlayerWindow+Rect;$point=New-Object OwnedPlayerWindow+Point
if(![OwnedPlayerWindow]::GetClientRect($handle,[ref]$rect) -or ![OwnedPlayerWindow]::ClientToScreen($handle,[ref]$point)){throw 'Cannot resolve owned client bounds.'}
$bitmap=New-Object Drawing.Bitmap ($rect.Right-$rect.Left),($rect.Bottom-$rect.Top)
$graphics=[Drawing.Graphics]::FromImage($bitmap)
try {$graphics.CopyFromScreen($point.X,$point.Y,0,0,$bitmap.Size);$bitmap.Save(($evidencePath+'/windows-native-menu.png'),[Drawing.Imaging.ImageFormat]::Png)}
finally {$graphics.Dispose();$bitmap.Dispose()}
@{player=$playerPath;pid=$process.Id;image=($evidencePath+'/windows-native-menu.png');width=$rect.Right;height=$rect.Bottom;foregroundVerified=$true} | ConvertTo-Json | Tee-Object -FilePath ($evidencePath+'/windows-native-window.json')
