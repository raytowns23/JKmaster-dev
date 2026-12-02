param([switch]$UseRealData)
$ErrorActionPreference = 'Stop'
$taskRoot = Split-Path -Parent $PSScriptRoot
& (Join-Path $PSScriptRoot 'build.ps1')
$taskOldData = $env:JKMASTER_DATA_DIR
try {
    if (-not $UseRealData) { $env:JKMASTER_DATA_DIR = Join-Path $taskRoot '.dev-data' }
    & (Join-Path $taskRoot 'JKmaster\bin\Release\net9.0-windows\JKmaster.exe')
} finally { $env:JKMASTER_DATA_DIR = $taskOldData }
