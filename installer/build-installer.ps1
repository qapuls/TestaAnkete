# Builds the ready-to-distribute installer: dist\ExamDesk-Setup-<version>-x64.exe
# Requirements: .NET 10 SDK, Inno Setup 6 (ISCC.exe).
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Set-Location $root

Write-Host '1/3 Running tests...'
dotnet test --project tests/ExamDesk.Tests
if ($LASTEXITCODE -ne 0) { throw 'Tests failed' }

Write-Host '2/3 Publishing self-contained Windows x64 build...'
if (Test-Path publish\ExamDesk) { Remove-Item publish\ExamDesk -Recurse -Force }
dotnet publish src/ExamDesk.Desktop -c Release -r win-x64 --self-contained true -p:PublishReadyToRun=true -p:DebugType=none -o publish/ExamDesk
if ($LASTEXITCODE -ne 0) { throw 'Publish failed' }

Write-Host '3/3 Compiling installer...'
$iscc = @("$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe", "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe", "$env:ProgramFiles\Inno Setup 6\ISCC.exe") |
    Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) { throw 'Inno Setup 6 (ISCC.exe) not found' }
& $iscc installer\ExamDesk.iss
if ($LASTEXITCODE -ne 0) { throw 'Installer compilation failed' }
Get-ChildItem dist\*.exe | Select-Object Name, @{ n = 'MB'; e = { [math]::Round($_.Length / 1MB, 1) } }
