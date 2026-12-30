# SPDX-License-Identifier: CC0-1.0
param([Parameter(Mandatory=$true)][int]$PlayerId,[Parameter(Mandatory=$true)][byte]$Key)
$ErrorActionPreference='Stop'
Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class StageOwnedWindow {
 [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
 [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")] public static extern void keybd_event(byte key,byte scan,uint flags,UIntPtr extra);
}
'@
$player=Get-Process -Id $PlayerId
$handle=$player.MainWindowHandle
if($handle -eq 0){throw 'Owned Player has no interactive window'}
[void][StageOwnedWindow]::SetForegroundWindow($handle)
if([StageOwnedWindow]::GetForegroundWindow() -ne $handle){[void](New-Object -ComObject WScript.Shell).AppActivate($PlayerId)}
Start-Sleep -Milliseconds 150
if([StageOwnedWindow]::GetForegroundWindow() -ne $handle){throw 'Owned Player is not foreground; no key sent'}
[StageOwnedWindow]::keybd_event($Key,0,0,[UIntPtr]::Zero)
Start-Sleep -Milliseconds 150
[StageOwnedWindow]::keybd_event($Key,0,2,[UIntPtr]::Zero)
