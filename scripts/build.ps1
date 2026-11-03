param([ValidateSet('Debug','Release')][string]$Configuration = 'Release')
$ErrorActionPreference = 'Stop'
$taskRoot = Split-Path -Parent $PSScriptRoot
$env:DOTNET_CLI_HOME = Join-Path $taskRoot '.buildhome'
$env:NUGET_PACKAGES = Join-Path $taskRoot '.packages'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
dotnet build (Join-Path $taskRoot 'JKplayer.sln') -c $Configuration -p:NuGetAudit=false
if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
