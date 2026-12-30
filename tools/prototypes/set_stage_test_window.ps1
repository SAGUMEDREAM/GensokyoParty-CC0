# SPDX-License-Identifier: CC0-1.0
param(
    [Parameter(Mandatory = $true)][int]$TargetProcessId,
    [ValidateSet('Restore', 'Minimize')][string]$Action = 'Restore'
)
$ErrorActionPreference = 'Stop'
$gpProcess = Get-Process -Id $TargetProcessId
$gpExecutable = [IO.Path]::GetFullPath($gpProcess.Path)
$gpBuilds = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../../Builds')) + [IO.Path]::DirectorySeparatorChar
$gpChromium = 'E:\CodexData\browser-runtime\browsers\chromium-1254\chrome-win64\chrome.exe'
if (-not (($gpProcess.ProcessName -eq 'GensokyoParty' -and $gpExecutable.StartsWith($gpBuilds, [StringComparison]::OrdinalIgnoreCase)) -or $gpExecutable.Equals($gpChromium, [StringComparison]::OrdinalIgnoreCase))) {
    throw 'Only an explicitly selected project test Player or the dedicated test Chromium may be changed.'
}
Add-Type -TypeDefinition @'
using System;
using System.Text;
using System.Runtime.InteropServices;
public static class GPTestWindow {
    public delegate bool EnumProc(IntPtr h, IntPtr p);
    [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc cb, IntPtr p);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint p);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll")] public static extern bool ShowWindowAsync(IntPtr h, int n);
}
'@
$gpWindows = [Collections.Generic.List[object]]::new()
[GPTestWindow]::EnumWindows({
    param($h, $p)
    $gpOwner = 0
    [void][GPTestWindow]::GetWindowThreadProcessId($h, [ref]$gpOwner)
    if ($gpOwner -eq $TargetProcessId) {
        $gpClass = [Text.StringBuilder]::new(256)
        [void][GPTestWindow]::GetClassName($h, $gpClass, 256)
        if ($gpClass.ToString() -eq 'UnityWndClass' -or $gpClass.ToString() -eq 'Chrome_WidgetWin_1') {
            [void][GPTestWindow]::ShowWindowAsync($h, $(if ($Action -eq 'Restore') { 9 } else { 6 }))
            $gpWindows.Add([pscustomobject]@{ handle = $h.ToInt64(); class = $gpClass.ToString() })
        }
    }
    return $true
}, [IntPtr]::Zero) | Out-Null
if ($gpWindows.Count -eq 0) { throw 'No test application window found.' }
Start-Sleep -Milliseconds 300
[pscustomobject]@{
    processId = $TargetProcessId
    action = $Action
    windows = @($gpWindows | ForEach-Object {
        [pscustomobject]@{ handle = $_.handle; class = $_.class; visible = [GPTestWindow]::IsWindowVisible([IntPtr]$_.handle); minimized = [GPTestWindow]::IsIconic([IntPtr]$_.handle) }
    })
} | ConvertTo-Json -Depth 4 -Compress
