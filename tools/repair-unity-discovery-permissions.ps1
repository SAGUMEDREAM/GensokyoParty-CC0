# SPDX-License-Identifier: CC0-1.0
# Run elevated only after the producer approves repairing this one discovery file.
$ErrorActionPreference = 'Stop'
$projectRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$target = [IO.Path]::GetFullPath((Join-Path $projectRoot 'Library/Pipeline/.unity-pipeline-port'))
if ($target -ne (Join-Path $projectRoot 'Library\Pipeline\.unity-pipeline-port')) {
    throw 'Unexpected discovery file path; no permissions were changed.'
}
if (-not (Test-Path -LiteralPath $target -PathType Leaf)) {
    throw 'The existing discovery file is missing; no permissions were changed.'
}
$identity = [Security.Principal.WindowsIdentity]::GetCurrent()
$principal = [Security.Principal.WindowsPrincipal]::new($identity)
if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    throw 'Administrator approval is required for this single-file ownership repair.'
}
$record = Join-Path $projectRoot 'output/polish-20261218/discovery-permission-repair.txt'
$lines = @("Target: $target", "Current user: $($identity.Name)", "UTC: $([DateTime]::UtcNow.ToString('O'))")
try { $lines += "Previous owner: $((Get-Acl -LiteralPath $target).Owner)" }
catch { $lines += 'Previous ACL could not be read (the reported recovery problem).' }
$lines | Set-Content -LiteralPath $record -Encoding UTF8
# No /R or /T: the only modified object is the exact discovery file above.
& takeown.exe /F $target 2>&1 | Out-File -LiteralPath $record -Append -Encoding UTF8
if ($LASTEXITCODE -ne 0) { throw 'Ownership repair failed; inspect the task log.' }
& icacls.exe $target /grant ($identity.Name + ':F') 2>&1 | Out-File -LiteralPath $record -Append -Encoding UTF8
if ($LASTEXITCODE -ne 0) { throw 'Current-user grant failed; inspect the task log.' }
# Check accessibility without printing the descriptor: it contains a local session token.
$stream = [IO.File]::Open($target, [IO.FileMode]::Open, [IO.FileAccess]::Read, [IO.FileShare]::ReadWrite)
$stream.Dispose()
'Single-file ownership and current-user access repaired. Descriptor contents were not printed.' |
    Add-Content -LiteralPath $record -Encoding UTF8
