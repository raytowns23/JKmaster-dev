param()

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$taskRoot = Split-Path -Parent $PSScriptRoot
$taskManifestPath = Join-Path $taskRoot 'player-config\dependency.json'
$taskDestination = Join-Path $taskRoot 'player-config\scripts\uosc\bin\ziggy-windows.exe'

function Get-NormalizedSha256([string]$Path) {
    return (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash.ToLowerInvariant()
}

if (-not (Test-Path -LiteralPath $taskManifestPath -PathType Leaf)) {
    throw "Missing uosc dependency manifest: $taskManifestPath"
}

$taskManifest = Get-Content -LiteralPath $taskManifestPath -Raw | ConvertFrom-Json
$taskUrl = [string]$taskManifest.url
$taskArchiveHash = ([string]$taskManifest.sha256).Trim().ToLowerInvariant()
$taskExpectedZiggyHash = ([string]$taskManifest.ziggySha256).Trim().ToLowerInvariant()

$taskParsedUrl = $null
if (-not [Uri]::TryCreate($taskUrl, [UriKind]::Absolute, [ref]$taskParsedUrl) -or $taskParsedUrl.Scheme -ne 'https') {
    throw 'player-config\dependency.json must contain an absolute HTTPS url.'
}
if ($taskArchiveHash -notmatch '^[0-9a-f]{64}$') {
    throw 'player-config\dependency.json contains an invalid archive SHA-256 value.'
}
if ($taskExpectedZiggyHash -notmatch '^[0-9a-f]{64}$') {
    throw 'player-config\dependency.json contains an invalid ziggy SHA-256 value.'
}

if (Test-Path -LiteralPath $taskDestination -PathType Leaf) {
    $taskActualZiggyHash = Get-NormalizedSha256 $taskDestination
    if ($taskActualZiggyHash -eq $taskExpectedZiggyHash) {
        Write-Output 'uosc ziggy dependency is ready.'
        return
    }

    throw "Existing ziggy-windows.exe failed SHA-256 validation. Remove the invalid file and run the build again. Expected $taskExpectedZiggyHash, got $taskActualZiggyHash."
}

$taskTempRoot = Join-Path ([IO.Path]::GetTempPath()) ('jkmaster-uosc-' + [Guid]::NewGuid().ToString('N'))
$taskArchivePath = Join-Path $taskTempRoot 'uosc.zip'
$taskExtractedZiggy = Join-Path $taskTempRoot 'ziggy-windows.exe'

New-Item -ItemType Directory -Path $taskTempRoot -Force | Out-Null
try {
    Write-Output "uosc ziggy is missing. Downloading $taskUrl"
    $taskCurl = Get-Command 'curl.exe' -ErrorAction SilentlyContinue
    if ($taskCurl) {
        & $taskCurl.Source --location --fail --silent --show-error --retry 5 --retry-delay 2 --connect-timeout 20 --max-time 600 --output $taskArchivePath $taskUrl
        if ($LASTEXITCODE -ne 0) {
            throw "curl failed to download uosc (exit code $LASTEXITCODE)."
        }
    } else {
        $taskOldSecurityProtocol = [Net.ServicePointManager]::SecurityProtocol
        try {
            [Net.ServicePointManager]::SecurityProtocol = $taskOldSecurityProtocol -bor [Net.SecurityProtocolType]::Tls12
            Invoke-WebRequest -Uri $taskUrl -OutFile $taskArchivePath -UseBasicParsing -Headers @{ 'User-Agent' = 'JKmaster dependency bootstrap' }
        } finally {
            [Net.ServicePointManager]::SecurityProtocol = $taskOldSecurityProtocol
        }
    }

    $taskActualArchiveHash = Get-NormalizedSha256 $taskArchivePath
    if ($taskActualArchiveHash -ne $taskArchiveHash) {
        throw "Downloaded uosc archive failed SHA-256 validation. Expected $taskArchiveHash, got $taskActualArchiveHash."
    }

    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $taskArchive = [IO.Compression.ZipFile]::OpenRead($taskArchivePath)
    try {
        $taskZiggyEntries = @($taskArchive.Entries | Where-Object {
            [IO.Path]::GetFileName($_.FullName.Replace('/', '\')) -ieq 'ziggy-windows.exe'
        })
        if ($taskZiggyEntries.Count -ne 1) {
            throw "Expected exactly one ziggy-windows.exe in the uosc archive, found $($taskZiggyEntries.Count)."
        }

        $taskInput = $taskZiggyEntries[0].Open()
        $taskOutput = [IO.File]::Create($taskExtractedZiggy)
        try {
            $taskInput.CopyTo($taskOutput)
        } finally {
            $taskOutput.Dispose()
            $taskInput.Dispose()
        }
    } finally {
        $taskArchive.Dispose()
    }

    $taskActualZiggyHash = Get-NormalizedSha256 $taskExtractedZiggy
    if ($taskActualZiggyHash -ne $taskExpectedZiggyHash) {
        throw "Extracted ziggy-windows.exe failed SHA-256 validation. Expected $taskExpectedZiggyHash, got $taskActualZiggyHash."
    }

    $taskDestinationDirectory = Split-Path -Parent $taskDestination
    New-Item -ItemType Directory -Path $taskDestinationDirectory -Force | Out-Null
    Move-Item -LiteralPath $taskExtractedZiggy -Destination $taskDestination
    Write-Output 'Downloaded and verified uosc ziggy dependency.'
} finally {
    if (Test-Path -LiteralPath $taskTempRoot) {
        Remove-Item -LiteralPath $taskTempRoot -Recurse -Force
    }
}
