# Builds both Windows installers:
#   dist\ExamDesk-Setup-<version>-x64.exe            - full version: works with the school server (PostgreSQL)
#   dist\ExamDeskDemo_Admin-Setup-<version>-x64.exe  - demo: own local database, fictional data, demo accounts, no server
# Requirements: .NET 10 SDK, Inno Setup 6 (ISCC.exe).
#
# For a school: build the full version with the server already set, so users only sign in:
#   build-installer.ps1 -ServerUrl 10.147.17.5 -ServerPin AA:BB:...   (pin = output of: sudo examdesk-ctl fingerprint)
param([string]$ServerUrl, [string]$ServerPin)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Set-Location $root

Write-Host '1/3 Running tests...'
dotnet test --project tests/ExamDesk.Tests
if ($LASTEXITCODE -ne 0) { throw 'Tests failed' }

$iscc = @("$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe", "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe", "$env:ProgramFiles\Inno Setup 6\ISCC.exe") |
    Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) { throw 'Inno Setup 6 (ISCC.exe) not found' }

foreach ($edition in 'Demo', 'Full') {
    Write-Host "2/3 Publishing $edition edition (self-contained Windows x64)..."
    $out = "publish\ExamDesk-$edition"
    if (Test-Path $out) { Remove-Item $out -Recurse -Force }
    dotnet publish src/ExamDesk.Desktop -c Release -r win-x64 --self-contained true -p:PublishReadyToRun=true -p:DebugType=none `
        -p:Edition=$edition -o $out
    if ($LASTEXITCODE -ne 0) { throw "Publish failed ($edition)" }
    if ($edition -eq 'Full' -and $ServerUrl) {
        $url = if ($ServerUrl -match '^https://') { $ServerUrl } else { "https://$ServerUrl" }
        $pin = ($ServerPin -replace '[^0-9A-Fa-f]', '').ToUpperInvariant()
        if ($ServerPin -and $pin.Length -ne 64) { throw 'ServerPin must be the fingerprint printed by: sudo examdesk-ctl fingerprint' }
        $json = [ordered]@{ url = $url.TrimEnd('/'); pin = $(if ($pin) { $pin } else { $null }) } | ConvertTo-Json
        [IO.File]::WriteAllText((Join-Path $root "$out\server.json"), $json, (New-Object Text.UTF8Encoding $false))
        Write-Host "    server preset: $url"
    }

    Write-Host "3/3 Compiling $edition installer..."
    & $iscc /Q "/DEdition=$edition" installer\ExamDesk.iss
    if ($LASTEXITCODE -ne 0) { throw "Installer compilation failed ($edition)" }
}
# names used by earlier builds
Remove-Item dist\ExamDesk-Full-Setup-*-x64.exe, dist\ExamDesk-Demo-Setup-*-x64.exe -ErrorAction SilentlyContinue
Get-ChildItem dist\*.exe | Select-Object Name, @{ n = 'MB'; e = { [math]::Round($_.Length / 1MB, 1) } }
