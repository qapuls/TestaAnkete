param([string]$Dotnet = 'dotnet')
$ErrorActionPreference = 'Stop'
Push-Location (Split-Path $PSScriptRoot -Parent)
try {
    & $Dotnet test tests/StudentTesting.Client.Tests/StudentTesting.Client.Tests.csproj
    if ($LASTEXITCODE) { throw 'Demo tests failed.' }
    & $Dotnet test tests/StudentTesting.Api.Tests/StudentTesting.Api.Tests.csproj
    if ($LASTEXITCODE) { throw 'API tests failed.' }
    & $Dotnet publish src/StudentTesting.Client/StudentTesting.Client.csproj -c Release -f net10.0-windows10.0.19041.0 -r win-x64 --self-contained true -p:TargetFrameworks=net10.0-windows10.0.19041.0 -p:WindowsPackageType=None -p:WindowsAppSDKSelfContained=true
    if ($LASTEXITCODE) { throw 'Windows publish failed.' }
    $compiler = @("$env:LOCALAPPDATA/Programs/Inno Setup 6/ISCC.exe", "${env:ProgramFiles(x86)}/Inno Setup 6/ISCC.exe") | Where-Object { Test-Path $_ } | Select-Object -First 1
    if (!$compiler) { throw 'Install Inno Setup 6 to build the installer.' }
    & ./installer/Generate-Artwork.ps1
    & $compiler installer/StudentTesting.iss
    if ($LASTEXITCODE) { throw 'Installer build failed.' }
    $installerDigest = Get-FileHash release/Windows-x64/Examiq-Demo-Setup-x64.exe -Algorithm SHA256
    Set-Content -LiteralPath release/Windows-x64/SHA256.txt -Value ($installerDigest.Hash + '  Examiq-Demo-Setup-x64.exe')
    $installerDigest | Format-List
} finally { Pop-Location }
