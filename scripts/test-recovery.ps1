$ErrorActionPreference = 'Stop'
$taskRoot = Split-Path -Parent $PSScriptRoot
& (Join-Path $PSScriptRoot 'build.ps1')
$taskRun = Join-Path $taskRoot ('artifacts\recovery-checks\' + [Guid]::NewGuid().ToString('N'))
$taskChecks = Join-Path $taskRoot 'JKplayer.RecoveryChecks\bin\Release\net9.0'
foreach ($taskVariant in @('original','recovered')) {
    $taskHost = Join-Path $taskRun "$taskVariant-host"
    New-Item -ItemType Directory -Path $taskHost -Force | Out-Null
    Copy-Item -Path (Join-Path $taskChecks '*') -Destination $taskHost -Recurse
    if ($taskVariant -eq 'original') {
        Copy-Item -LiteralPath (Join-Path $taskRoot '.recovery\original\JKplayer.Core.dll') -Destination (Join-Path $taskHost 'JKplayer.Core.dll') -Force
    }
    $taskFixture = Join-Path $taskRun "$taskVariant-fixture"
    dotnet (Join-Path $taskHost 'JKplayer.RecoveryChecks.dll') $taskFixture
    if ($LASTEXITCODE -ne 0) { throw "$taskVariant recovery checks failed." }
}
$taskOriginal = Get-Content -LiteralPath (Join-Path $taskRun 'original-fixture\results.json') -Raw
$taskRecovered = Get-Content -LiteralPath (Join-Path $taskRun 'recovered-fixture\results.json') -Raw
if ($taskOriginal -cne $taskRecovered) { throw "Original and recovered results differ. Inspect $taskRun" }
Write-Output "Original and recovered observations match. Results: $taskRun"
