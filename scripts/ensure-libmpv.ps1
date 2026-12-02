param()

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$taskRoot = Split-Path -Parent $PSScriptRoot
$taskManifestPath = Join-Path $taskRoot 'dependency.json'
$taskDllHashPath = Join-Path $taskRoot 'native\libmpv-2.dll.sha256'
$taskDestination = Join-Path $taskRoot 'native\libmpv-2.dll'

function Get-NormalizedSha256([string]$Path) {
    return (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash.ToLowerInvariant()
}

if (-not (Test-Path -LiteralPath $taskManifestPath -PathType Leaf)) {
    throw "Missing dependency manifest: $taskManifestPath"
}
if (-not (Test-Path -LiteralPath $taskDllHashPath -PathType Leaf)) {
    throw "Missing libmpv hash file: $taskDllHashPath"
}

$taskManifest = Get-Content -LiteralPath $taskManifestPath -Raw | ConvertFrom-Json
$taskUrl = [string]$taskManifest.url
$taskArchiveHash = ([string]$taskManifest.sha256).Trim().ToLowerInvariant()
$taskExpectedDllHash = ((Get-Content -LiteralPath $taskDllHashPath -Raw).Trim() -split '\s+')[0].ToLowerInvariant()

$taskParsedUrl = $null
if (-not [Uri]::TryCreate($taskUrl, [UriKind]::Absolute, [ref]$taskParsedUrl) -or $taskParsedUrl.Scheme -ne 'https') {
    throw 'dependency.json must contain an absolute HTTPS url.'
}
if ($taskArchiveHash -notmatch '^[0-9a-f]{64}$') {
    throw 'dependency.json contains an invalid SHA-256 value.'
}
if ($taskExpectedDllHash -notmatch '^[0-9a-f]{64}$') {
    throw 'native\libmpv-2.dll.sha256 contains an invalid SHA-256 value.'
}

if (Test-Path -LiteralPath $taskDestination -PathType Leaf) {
    $taskActualDllHash = Get-NormalizedSha256 $taskDestination
    if ($taskActualDllHash -eq $taskExpectedDllHash) {
        Write-Output 'libmpv dependency is ready.'
        return
    }

    throw "Existing native\libmpv-2.dll failed SHA-256 validation. Remove the invalid file and run the build again. Expected $taskExpectedDllHash, got $taskActualDllHash."
}

$taskTempRoot = Join-Path ([IO.Path]::GetTempPath()) ('jkmaster-libmpv-' + [Guid]::NewGuid().ToString('N'))
$taskArchivePath = Join-Path $taskTempRoot 'libmpv.zip'
$taskExtractedDll = Join-Path $taskTempRoot 'libmpv-2.dll'

New-Item -ItemType Directory -Path $taskTempRoot -Force | Out-Null
try {
    Write-Output "libmpv is missing. Downloading $taskUrl"
    $taskCurl = Get-Command 'curl.exe' -ErrorAction SilentlyContinue
    if ($taskCurl) {
        & $taskCurl.Source --location --fail --silent --show-error --retry 5 --retry-delay 2 --connect-timeout 20 --max-time 600 --output $taskArchivePath $taskUrl
        if ($LASTEXITCODE -ne 0) {
            throw "curl failed to download libmpv (exit code $LASTEXITCODE)."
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
        throw "Downloaded libmpv archive failed SHA-256 validation. Expected $taskArchiveHash, got $taskActualArchiveHash."
    }

    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $taskArchive = [IO.Compression.ZipFile]::OpenRead($taskArchivePath)
    try {
        $taskDllEntries = @($taskArchive.Entries | Where-Object {
            [IO.Path]::GetFileName($_.FullName.Replace('/', '\')) -ieq 'libmpv-2.dll'
        })
        if ($taskDllEntries.Count -ne 1) {
            throw "Expected exactly one libmpv-2.dll in the archive, found $($taskDllEntries.Count)."
        }

        $taskInput = $taskDllEntries[0].Open()
        $taskOutput = [IO.File]::Create($taskExtractedDll)
        try {
            $taskInput.CopyTo($taskOutput)
        } finally {
            $taskOutput.Dispose()
            $taskInput.Dispose()
        }
    } finally {
        $taskArchive.Dispose()
    }

    $taskActualDllHash = Get-NormalizedSha256 $taskExtractedDll
    if ($taskActualDllHash -ne $taskExpectedDllHash) {
        throw "Extracted libmpv-2.dll failed SHA-256 validation. Expected $taskExpectedDllHash, got $taskActualDllHash."
    }

    $taskNativeDirectory = Split-Path -Parent $taskDestination
    New-Item -ItemType Directory -Path $taskNativeDirectory -Force | Out-Null
    Move-Item -LiteralPath $taskExtractedDll -Destination $taskDestination
    Write-Output 'Downloaded and verified native\libmpv-2.dll.'
} finally {
    if (Test-Path -LiteralPath $taskTempRoot) {
        Remove-Item -LiteralPath $taskTempRoot -Recurse -Force
    }
}
