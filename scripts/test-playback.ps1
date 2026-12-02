param([string]$Fixtures)
$ErrorActionPreference = 'Stop'
$taskRoot = Split-Path -Parent $PSScriptRoot
$taskUseGeneratedFixtures = -not $Fixtures
if ($taskUseGeneratedFixtures) { $Fixtures = Join-Path $taskRoot 'artifacts\media-fixtures' }
$taskMissingFixtures = @('sample-video.avi','sample-image.png','sample-audio.wav') | Where-Object {
    -not (Test-Path -LiteralPath (Join-Path $Fixtures $_))
}
if ($taskMissingFixtures -and $taskUseGeneratedFixtures) {
    $env:DOTNET_CLI_HOME = Join-Path $taskRoot '.buildhome'
    $env:NUGET_PACKAGES = Join-Path $taskRoot '.packages'
    $env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
    dotnet run --project (Join-Path $PSScriptRoot 'FixtureGenerator\FixtureGenerator.csproj') -c Release -- $Fixtures
    if ($LASTEXITCODE -ne 0) { throw 'Media fixture generation failed.' }
}
foreach ($taskName in @('sample-video.avi','sample-image.png','sample-audio.wav')) {
    if (-not (Test-Path -LiteralPath (Join-Path $Fixtures $taskName))) { throw "Missing fixture: $taskName" }
}
& (Join-Path $PSScriptRoot 'build.ps1')
$taskRun = Join-Path $taskRoot ('artifacts\playback-checks\' + [Guid]::NewGuid().ToString('N'))
$taskChecks = Join-Path $taskRoot 'JKmaster.PlaybackChecks\bin\Release\net9.0-windows'
New-Item -ItemType Directory -Path $taskRun -Force | Out-Null
$taskResult = Join-Path $taskRun 'current.json'
dotnet (Join-Path $taskChecks 'JKmaster.PlaybackChecks.dll') $Fixtures $taskResult
if ($LASTEXITCODE -ne 0) { throw 'Playback checks failed.' }
Write-Output "Playback observations passed. Results: $taskRun"
