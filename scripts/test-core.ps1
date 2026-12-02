$ErrorActionPreference = 'Stop'
$taskRoot = Split-Path -Parent $PSScriptRoot
& (Join-Path $PSScriptRoot 'build.ps1')
$taskRun = Join-Path $taskRoot ('artifacts\core-checks\' + [Guid]::NewGuid().ToString('N'))
$taskChecks = Join-Path $taskRoot 'JKmaster.CoreChecks\bin\Release\net9.0'
$taskFixture = Join-Path $taskRun 'current-fixture'
dotnet (Join-Path $taskChecks 'JKmaster.CoreChecks.dll') $taskFixture
if ($LASTEXITCODE -ne 0) { throw 'Core checks failed.' }
Write-Output "Core checks passed. Results: $taskRun"
