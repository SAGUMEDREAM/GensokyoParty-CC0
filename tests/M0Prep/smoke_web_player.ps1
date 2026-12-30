# SPDX-License-Identifier: CC0-1.0
param(
    [Parameter(Mandatory)][string]$BuildDirectory,
    [Parameter(Mandatory)][string]$EvidenceDirectory,
    [Parameter(Mandatory)][string]$Chromium
)

$ErrorActionPreference = 'Stop'
$buildPath = (Resolve-Path -LiteralPath $BuildDirectory).Path
$evidencePath = (Resolve-Path -LiteralPath $EvidenceDirectory).Path
$browserPath = (Resolve-Path -LiteralPath $Chromium).Path
$serverScript = Join-Path $PSScriptRoot 'serve_web_player.py'
$python = (Get-Command python).Source
$session = 'gp-m0-web-' + [guid]::NewGuid().ToString('N').Substring(0, 10)
$profile = New-Item -ItemType Directory -Path (Join-Path ([IO.Path]::GetTempPath()) $session)
$portFile = Join-Path $profile.FullName 'DevToolsActivePort'
$serverOutput = Join-Path $evidencePath 'web-http.txt'
$serverErrors = Join-Path $evidencePath 'web-http-requests.log'
$browser = $null
$server = $null

function Invoke-WebSmokeCli {
    $lines = & playwright-cli "-s=$session" @args | Out-String
    if ($LASTEXITCODE -ne 0 -or $lines -match '### Error') { throw $lines }
    Add-Content -LiteralPath 'web-browser-commands.log' -Value $lines
    $lines
}

function Wait-ForFile($path, $process) {
    for ($attempt = 0; $attempt -lt 40; $attempt++) {
        if ($process.HasExited) { throw "Process exited at startup: $($process.ExitCode)" }
        if ((Test-Path -LiteralPath $path) -and (Get-Item -LiteralPath $path).Length -gt 0) { return }
        Start-Sleep -Milliseconds 250
    }
    throw "Startup file was not created: $path"
}

Push-Location -LiteralPath $evidencePath
try {
    $server = Start-Process -FilePath $python -ArgumentList @('"' + $serverScript + '"', '"' + $buildPath + '"') `
        -WindowStyle Hidden -RedirectStandardOutput $serverOutput -RedirectStandardError $serverErrors -PassThru
    Wait-ForFile $serverOutput $server
    $url = Get-Content -LiteralPath $serverOutput -TotalCount 1
    if ($url -notmatch '^http://127\.0\.0\.1:\d+/$') { throw 'HTTP listener is not loopback.' }

    $browser = Start-Process -FilePath $browserPath -ArgumentList @('--headless=new', '--disable-extensions', '--no-first-run',
        '--window-size=1440,900', '--remote-debugging-address=127.0.0.1', '--remote-debugging-port=0',
        ('"--user-data-dir=' + $profile.FullName + '"'), 'about:blank') -WindowStyle Hidden -PassThru
    Wait-ForFile $portFile $browser
    $port = Get-Content -LiteralPath $portFile -TotalCount 1
    $endpoint = "http://127.0.0.1:$port"
    Invoke-RestMethod "$endpoint/json/version" | Select-Object Browser,'Protocol-Version' |
        ConvertTo-Json | Set-Content -LiteralPath 'web-browser-version.json'
    $attach = & playwright-cli attach --session $session --cdp $endpoint | Out-String
    Add-Content -LiteralPath 'web-browser-commands.log' -Value $attach
    if ($LASTEXITCODE -ne 0 -or $attach -match '### Error') { throw $attach }
    Invoke-WebSmokeCli goto $url | Out-Null
    Invoke-WebSmokeCli snapshot | Out-Null

    $deadline = (Get-Date).AddSeconds(60)
    $fixtureSeen = $false
    do {
        Start-Sleep -Seconds 2
        $console = Invoke-WebSmokeCli console info --all
        $fixtureSeen = $console -match 'GP M0 fixture PASS' -or
            [bool](Get-ChildItem -LiteralPath '.playwright-cli' -Filter 'console-*.log' -ErrorAction SilentlyContinue |
                Select-String -SimpleMatch 'GP M0 fixture PASS' | Select-Object -First 1)
    } until ($fixtureSeen -or (Get-Date) -ge $deadline)
    if (!$fixtureSeen) { throw 'Unity player console did not report the fixed AOT fixture.' }

    Invoke-WebSmokeCli screenshot '#unity-canvas' --filename=web-player-start.png | Out-Null
    Invoke-WebSmokeCli click '#unity-canvas' | Out-Null
    Invoke-WebSmokeCli press Space | Out-Null
    Start-Sleep -Seconds 2
    Invoke-WebSmokeCli screenshot '#unity-canvas' --filename=web-player-after-space.png | Out-Null
    Invoke-WebSmokeCli console info --all | Out-Null
    & $python -c "from PIL import Image, ImageChops; a,b=[Image.open(p).convert('RGB') for p in ('web-player-start.png','web-player-after-space.png')]; box=(a.width//3,0,a.width,a.height); assert ImageChops.difference(a.crop(box),b.crop(box)).getbbox(), 'board did not change'; print('board changed after Space')" |
        Set-Content -LiteralPath 'web-input-result.txt'
    if ($LASTEXITCODE -ne 0) { throw 'The browser board did not change after Space.' }
} finally {
    & playwright-cli "-s=$session" detach | Out-Null
    if ($browser -and !$browser.HasExited) { Stop-Process -Id $browser.Id }
    if ($server -and !$server.HasExited) { Stop-Process -Id $server.Id }
    Pop-Location
}
