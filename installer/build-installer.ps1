# Builds both Windows installers:
#   dist\ExamDesk-Setup-<version>-x64.exe            - full version: works with the school server (PostgreSQL)
#   dist\ExamDeskDemo_Admin-Setup-<version>-x64.exe  - demo: own local database, fictional data, demo accounts, no server
# Requirements: .NET 10 SDK, Inno Setup 6 (ISCC.exe).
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

    Write-Host "3/3 Compiling $edition installer..."
    & $iscc /Q "/DEdition=$edition" installer\ExamDesk.iss
    if ($LASTEXITCODE -ne 0) { throw "Installer compilation failed ($edition)" }
}
# names used by earlier builds
Remove-Item dist\ExamDesk-Full-Setup-*-x64.exe, dist\ExamDesk-Demo-Setup-*-x64.exe -ErrorAction SilentlyContinue
Get-ChildItem dist\*.exe | Select-Object Name, @{ n = 'MB'; e = { [math]::Round($_.Length / 1MB, 1) } }
