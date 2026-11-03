param([string]$SourceDirectory = 'D:\JKplayer')
& (Join-Path $PSScriptRoot 'restore-dependencies.ps1') -SourceDirectory $SourceDirectory -Component uosc
