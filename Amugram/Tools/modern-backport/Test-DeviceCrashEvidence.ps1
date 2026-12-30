$ErrorActionPreference = 'Stop'
$script = Join-Path $PSScriptRoot 'Get-DeviceCrashEvidence.ps1'
$source = Get-Content -LiteralPath $script -Raw
if ($source -match 'Invoke-WebRequest[^\r\n]*-Method\s+(Post|Delete|Put|Patch)' -or
    $source -match 'WinAppDeployCmd|/api/taskmanager/app') {
    throw 'Crash evidence collection must not change or launch the app.'
}
$root = Join-Path ([IO.Path]::GetTempPath()) ('CrashEvidenceTest-' + [guid]::NewGuid().ToString('N'))
$global:CrashEvidenceTestRequests = @()
$current = 'SwellLobster338.Amugram_26.12.6229.245_arm__5y8gw2zkhyjkg'
$old = 'SwellLobster338.Amugram_26.12.6229.226_arm__5y8gw2zkhyjkg'
function Invoke-WebRequest {
    param([string]$Uri, [string]$Method, [int]$TimeoutSec, [switch]$UseBasicParsing, [string]$OutFile)
    if ($Method -ne 'Get') { throw 'Non-GET request' }
    $global:CrashEvidenceTestRequests += $Uri
    if ($OutFile) {
        [IO.File]::WriteAllText($OutFile, 'mock evidence')
        return [pscustomobject]@{ StatusCode = 200 }
    }
    $content = if ($Uri -match '/packages$') {
        @{ InstalledPackages = @(
            @{ Name = 'Amugram'; PackageFullName = $old; Version = @{ Build = 6229; Revision = 226 } },
            @{ Name = 'Amugram'; PackageFullName = $current; Version = @{ Build = 6229; Revision = 245 } }
        ) } | ConvertTo-Json -Depth 6
    } elseif ($Uri -match '/crashcontrol\?') {
        @{ CrashDumpEnabled = $false } | ConvertTo-Json
    } elseif ($Uri -match '/dumps$') {
        @{ CrashDumps = @(
            @{ PackageFullName = $old; FileName = 'Amugram.exe.226.dmp'; FileSize = 10; FileDate = 'old' },
            @{ PackageFullName = $current; FileName = 'Amugram.exe.245.dmp'; FileSize = 10; FileDate = 'new' },
            @{ PackageFullName = $current; FileName = '../escape.dmp'; FileSize = 10; FileDate = 'bad' }
        ) } | ConvertTo-Json -Depth 6
    } elseif ($Uri -match '/apps/files\?') {
        @{ Items = @(
            @{ Name = 'PortStartup.txt'; FileSize = 100 },
            @{ Name = 'PortLastUnhandled.txt'; FileSize = 100 },
            @{ Name = 'secret.txt'; FileSize = 100 },
            @{ Name = 'MiniAppTrace.txt'; FileSize = 5000000 }
        ) } | ConvertTo-Json -Depth 6
    } else { throw "Unexpected URL $Uri" }
    return [pscustomobject]@{ StatusCode = 200; Content = $content }
}
try {
    $manifestPath = & $script -DevicePortalBaseUri 'http://mock' -OutputDirectory $root
    $manifest = Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json
    if ($manifest.packageFullName -ne $current -or $manifest.crashControl.enabled -ne $false -or
        $manifest.dumpList.packageDumps.Count -ne 1 -or
        $manifest.dumpList.packageDumps[0].fileName -ne 'Amugram.exe.245.dmp') {
        throw 'Collector selected incorrect package, dump or crash-control state.'
    }
    $folder = Split-Path -Parent $manifestPath
    foreach ($name in @('Amugram.exe.245.dmp', 'PortStartup.txt', 'PortLastUnhandled.txt')) {
        if (!(Test-Path -LiteralPath (Join-Path $folder $name))) { throw "Missing saved evidence: $name" }
    }
    foreach ($name in @('Amugram.exe.226.dmp', 'secret.txt', 'MiniAppTrace.txt')) {
        if (Test-Path -LiteralPath (Join-Path $folder $name)) { throw "Unexpected evidence: $name" }
    }
    if (@($global:CrashEvidenceTestRequests | Where-Object { $_ -match '/crashcontrol\?' }).Count -ne 1) {
        throw 'Crash-control state was changed or omitted.'
    }
    'PASS: read-only WDP collector selects current package, bounds files and records dump status.'
} finally {
    Remove-Item -LiteralPath $root -Recurse -Force -ErrorAction SilentlyContinue
    Remove-Variable -Name CrashEvidenceTestRequests -Scope Global -ErrorAction SilentlyContinue
}
