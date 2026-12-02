param([string]$CompilerPath, [string]$Version = '1.1.0')
$ErrorActionPreference = 'Stop'
$taskRoot = Split-Path -Parent $PSScriptRoot
if (-not $CompilerPath) {
    $CompilerPath = Join-Path $taskRoot '.tools\InnoSetup\ISCC.exe'
    if (-not (Test-Path -LiteralPath $CompilerPath)) {
        $taskCompiler = Get-Command ISCC.exe -ErrorAction SilentlyContinue
        if ($taskCompiler) { $CompilerPath = $taskCompiler.Source }
    }
}
if (-not $CompilerPath -or -not (Test-Path -LiteralPath $CompilerPath)) {
    throw 'Inno Setup 6.7+ is required. Supply -CompilerPath with the path to ISCC.exe. Building the app itself does not require Inno Setup.'
}
& (Join-Path $PSScriptRoot 'publish.ps1') -SelfContained
$taskPayload = Join-Path $taskRoot 'dist\JKmaster'
$taskRuntime = Get-Content -LiteralPath (Join-Path $taskPayload 'JKmaster.runtimeconfig.json') -Raw | ConvertFrom-Json
if (-not $taskRuntime.runtimeOptions.includedFrameworks) { throw 'Installer payload must include its runtime.' }
foreach ($taskFile in @('JKmaster.exe','JKmaster.dll','JKmaster.Core.dll','libmpv-2.dll','coreclr.dll','player-config\scripts\uosc\main.lua','player-config\scripts\uosc\bin\ziggy-windows.exe')) {
    if (-not (Test-Path -LiteralPath (Join-Path $taskPayload $taskFile))) { throw "Missing payload file: $taskFile" }
}
& $CompilerPath "/DAppVersion=$Version" "/DPayloadDir=$taskPayload" (Join-Path $taskRoot 'installer\JKmaster.iss')
if ($LASTEXITCODE -ne 0) { throw 'Installer compilation failed.' }
$taskSetup = Join-Path $taskRoot 'dist\installer\Setup.exe'
((Get-FileHash -LiteralPath $taskSetup -Algorithm SHA256).Hash.ToLowerInvariant() + '  Setup.exe') | Set-Content -LiteralPath ($taskSetup + '.sha256') -Encoding ascii
Write-Output "Ready: $taskSetup"
