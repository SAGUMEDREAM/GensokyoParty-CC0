# SPDX-License-Identifier: CC0-1.0
$previewPidFile = Join-Path $PSScriptRoot 'preview.pid'
if (Test-Path -LiteralPath $previewPidFile) {
    $previewProcess = Get-Process -Id ([int](Get-Content -LiteralPath $previewPidFile)) -ErrorAction SilentlyContinue
    $previewExpected = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot 'StagePreview.exe'))
    if ($previewProcess -and $previewProcess.Path -eq $previewExpected) { Stop-Process -Id $previewProcess.Id }
}
