param([string]$Fixtures)
$ErrorActionPreference = 'Stop'
$taskRoot = Split-Path -Parent $PSScriptRoot
if (-not $Fixtures) { $Fixtures = Join-Path $taskRoot 'artifacts\media-fixtures' }
foreach ($taskName in @('recovery-video.avi','recovery-image.png','recovery-audio.wav')) {
    if (-not (Test-Path -LiteralPath (Join-Path $Fixtures $taskName))) { throw "Missing fixture: $taskName" }
}
& (Join-Path $PSScriptRoot 'build.ps1')
$taskRun = Join-Path $taskRoot ('artifacts\playback-checks\' + [Guid]::NewGuid().ToString('N'))
$taskChecks = Join-Path $taskRoot 'JKplayer.PlaybackChecks\bin\Release\net9.0-windows'
foreach ($taskVariant in @('original','recovered')) {
    $taskHost = Join-Path $taskRun $taskVariant
    New-Item -ItemType Directory -Path $taskHost -Force | Out-Null
    Copy-Item -Path (Join-Path $taskChecks '*') -Destination $taskHost -Recurse
    if ($taskVariant -eq 'original') {
        foreach ($taskAssembly in @('JKplayer.dll','JKplayer.Core.dll')) {
            Copy-Item -LiteralPath (Join-Path $taskRoot ".recovery\original\$taskAssembly") -Destination (Join-Path $taskHost $taskAssembly) -Force
        }
    }
    dotnet (Join-Path $taskHost 'JKplayer.PlaybackChecks.dll') $Fixtures (Join-Path $taskRun "$taskVariant.json")
    if ($LASTEXITCODE -ne 0) { throw "$taskVariant playback checks failed." }
}
if ((Get-Content -LiteralPath (Join-Path $taskRun 'original.json') -Raw) -cne (Get-Content -LiteralPath (Join-Path $taskRun 'recovered.json') -Raw)) { throw "Playback observations differ. Inspect $taskRun" }
Write-Output "Original and recovered playback observations and decoded pixel hashes match. Results: $taskRun"
