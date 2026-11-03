param([string]$SourceDirectory = 'D:\JKplayer', [ValidateSet('all','mpv','uosc')][string]$Component = 'all')
$ErrorActionPreference = 'Stop'
$taskRoot = Split-Path -Parent $PSScriptRoot
if ($Component -in @('all','mpv')) {
    $taskSource = Join-Path $SourceDirectory 'libmpv-2.dll'
    $taskExpected = (Get-Content -LiteralPath (Join-Path $taskRoot 'native\libmpv-2.dll.sha256') -Raw).Trim().Split(' ')[0]
    if ((Get-FileHash -LiteralPath $taskSource -Algorithm SHA256).Hash -ne $taskExpected) { throw 'libmpv hash differs from the recovery baseline.' }
    Copy-Item -LiteralPath $taskSource -Destination (Join-Path $taskRoot 'native\libmpv-2.dll') -Force
}
if ($Component -in @('all','uosc')) {
    $taskSource = Join-Path $SourceDirectory 'player-config'
    if (-not (Test-Path -LiteralPath (Join-Path $taskSource 'scripts\uosc\main.lua'))) { throw 'Source directory has no complete uosc installation.' }
    # Copy the contents, keeping the same player-config directory depth on repeated runs.
    New-Item -ItemType Directory -Path (Join-Path $taskRoot 'player-config') -Force | Out-Null
    Copy-Item -Path (Join-Path $taskSource '*') -Destination (Join-Path $taskRoot 'player-config') -Recurse -Force
}
