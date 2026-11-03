param([switch]$UseRealData)
$ErrorActionPreference = 'Stop'
$taskRoot = Split-Path -Parent $PSScriptRoot
& (Join-Path $PSScriptRoot 'build.ps1')
$taskOldData = $env:JKPLAYER_DATA_DIR
try {
    if (-not $UseRealData) { $env:JKPLAYER_DATA_DIR = Join-Path $taskRoot '.dev-data' }
    & (Join-Path $taskRoot 'JKplayer\bin\Release\net9.0-windows\JKplayer.exe')
} finally { $env:JKPLAYER_DATA_DIR = $taskOldData }
