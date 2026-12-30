# SPDX-License-Identifier: CC0-1.0
param([switch]$NoBrowser)
$ErrorActionPreference = 'Stop'
$previewRoot = $PSScriptRoot
$previewUrl = 'http://127.0.0.1:18741'
$previewReady = $false
try { $previewReady = (Invoke-RestMethod "$previewUrl/health" -TimeoutSec 1).kind -eq 'gensokyo-portrait-preview' } catch { }
if (-not $previewReady) {
    if (Get-NetTCPConnection -State Listen -LocalPort 18741 -ErrorAction SilentlyContinue) {
        throw 'Port 18741 is occupied by another service. Close that service or use the running preview.'
    }
    $previewExe = Join-Path $previewRoot 'StagePreview.exe'
    $previewProcess = Start-Process -FilePath $previewExe -WorkingDirectory $previewRoot -WindowStyle Hidden -PassThru -RedirectStandardOutput (Join-Path $previewRoot 'preview-stdout.log') -RedirectStandardError (Join-Path $previewRoot 'preview-stderr.log')
    $previewProcess.Id | Set-Content -LiteralPath (Join-Path $previewRoot 'preview.pid')
    for ($previewAttempt = 0; $previewAttempt -lt 30; $previewAttempt++) {
        Start-Sleep -Milliseconds 200
        try { $previewReady = (Invoke-RestMethod "$previewUrl/health" -TimeoutSec 1).kind -eq 'gensokyo-portrait-preview' } catch { }
        if ($previewReady) { break }
    }
    if (-not $previewReady) { throw 'Preview did not become ready. Read preview-stderr.log in this folder.' }
}
if (-not $NoBrowser) { Start-Process $previewUrl }
Write-Output $previewUrl
