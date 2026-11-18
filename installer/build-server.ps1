# Builds the Ubuntu server package: dist\ExamDesk-Server-<version>-linux-x64.tar.gz
# On the server:  tar xzf ExamDesk-Server-*.tar.gz && cd ExamDesk-Server && sudo bash install.sh
# Requirements: .NET 10 SDK (Windows tar.exe is part of Windows 10/11).
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Set-Location $root
$version = ([xml](Get-Content Directory.Build.props)).Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1

Write-Host '1/3 Publishing self-contained Linux x64 server...'
$stage = 'publish\ExamDesk-Server'
if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
dotnet publish src/ExamDesk.Server -c Release -r linux-x64 --self-contained true -p:DebugType=none -p:InvariantGlobalization=false -o "$stage\app"
if ($LASTEXITCODE -ne 0) { throw 'Publish failed' }

Write-Host '2/3 Adding install scripts (LF line endings)...'
foreach ($f in Get-ChildItem deploy\ubuntu -File) {
    $text = [IO.File]::ReadAllText($f.FullName) -replace "`r`n", "`n"
    [IO.File]::WriteAllText((Join-Path $root "$stage\$($f.Name)"), $text, (New-Object Text.UTF8Encoding $false))
}

Write-Host '3/3 Packing...'
New-Item -ItemType Directory -Force dist | Out-Null
$out = "dist\ExamDesk-Server-$version-linux-x64.tar.gz"
if (Test-Path $out) { Remove-Item $out }
tar.exe -czf $out -C publish ExamDesk-Server
if ($LASTEXITCODE -ne 0) { throw 'tar failed' }
Get-Item $out | Select-Object Name, @{ n = 'MB'; e = { [math]::Round($_.Length / 1MB, 1) } }
