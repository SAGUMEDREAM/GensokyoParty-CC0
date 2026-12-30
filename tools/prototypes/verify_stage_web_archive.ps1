param(
    [Parameter(Mandatory=$true)][string]$Archive,
    [Parameter(Mandatory=$true)][string]$Manifest
)
$ErrorActionPreference = 'Stop'
$report = Get-Content -LiteralPath $Manifest -Raw | ConvertFrom-Json
$expected = @{}
$prefix = (Split-Path -Leaf $report.build) + '/'
foreach ($entry in $report.entries) { $expected[$prefix + $entry.path] = $entry }
$zip = [System.IO.Compression.ZipFile]::OpenRead((Resolve-Path -LiteralPath $Archive))
$verified = 0
try {
    foreach ($entry in $zip.Entries) {
        if ($entry.FullName.EndsWith('/')) { continue }
        if (-not $expected.ContainsKey($entry.FullName)) { throw "Unexpected ZIP entry: $($entry.FullName)" }
        $source = $expected[$entry.FullName]
        if ($entry.Length -ne $source.bytes) { throw "ZIP size mismatch: $($entry.FullName)" }
        $stream = $entry.Open()
        $sha = [System.Security.Cryptography.SHA256]::Create()
        try { $hash = [Convert]::ToHexString($sha.ComputeHash($stream)).ToLowerInvariant() }
        finally { $sha.Dispose(); $stream.Dispose() }
        if ($hash -ne $source.sha256) { throw "ZIP SHA256 mismatch: $($entry.FullName)" }
        $expected.Remove($entry.FullName)
        $verified++
    }
    if ($expected.Count -ne 0) { throw "ZIP missing $($expected.Count) expected files" }
}
finally { $zip.Dispose() }
@{ result='PASS'; verifiedFiles=$verified; algorithm='SHA-256 of each decompressed ZIP entry' } | ConvertTo-Json -Compress
