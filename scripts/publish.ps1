param([switch]$SelfContained)
$ErrorActionPreference = 'Stop'
$taskRoot = Split-Path -Parent $PSScriptRoot
$env:DOTNET_CLI_HOME = Join-Path $taskRoot '.buildhome'
$env:NUGET_PACKAGES = Join-Path $taskRoot '.packages'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$taskDestination = Join-Path $taskRoot 'dist\JKmaster'
& (Join-Path $PSScriptRoot 'ensure-libmpv.ps1')
& (Join-Path $PSScriptRoot 'ensure-uosc.ps1')
dotnet publish (Join-Path $taskRoot 'JKmaster\JKmaster.csproj') -c Release -r win-x64 --self-contained $SelfContained.IsPresent.ToString().ToLowerInvariant() -o $taskDestination -p:NuGetAudit=false
if ($LASTEXITCODE -ne 0) { throw 'Publish failed.' }
Copy-Item -LiteralPath (Join-Path $taskRoot 'JKmaster\app.ico') -Destination (Join-Path $taskDestination 'JKmaster.ico') -Force
Write-Output "Ready: $taskDestination\JKmaster.exe"
