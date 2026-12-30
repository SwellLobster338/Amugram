param(
    [string]$DevicePortalBaseUri = 'http://127.0.0.1:10080',
    [string]$PackageFullName,
    [Parameter(Mandatory = $true)]
    [string]$OutputDirectory
)

$ErrorActionPreference = 'Stop'
$base = $DevicePortalBaseUri.TrimEnd('/')
$run = Join-Path $OutputDirectory ([DateTime]::UtcNow.ToString('yyyyMMddTHHmmssfffZ'))
New-Item -ItemType Directory -Path $run -ErrorAction Stop | Out-Null
$report = [ordered]@{
    capturedUtc = [DateTime]::UtcNow.ToString('o')
    packageFullName = $null
    crashControl = [ordered]@{ status = 'unavailable'; enabled = $null; httpStatus = $null }
    dumpList = [ordered]@{ status = 'unavailable'; httpStatus = $null; packageDumps = @() }
    files = @()
    errors = @()
}

function Get-StatusCode($exception) {
    if ($exception.Response) {
        try { return [int]$exception.Response.StatusCode } catch { }
    }
    return $null
}
function Get-Json([string]$uri, [int]$timeout = 20) {
    $response = Invoke-WebRequest -Uri $uri -Method Get -TimeoutSec $timeout -UseBasicParsing
    if ([int]$response.StatusCode -ne 200) { throw "HTTP $($response.StatusCode)" }
    return $response.Content | ConvertFrom-Json -Depth 12
}
function Get-RemoteFile([string]$uri, [string]$name, [int]$timeout = 30) {
    $destination = Join-Path $run $name
    try {
        $response = Invoke-WebRequest -Uri $uri -Method Get -TimeoutSec $timeout -UseBasicParsing -OutFile $destination -PassThru
        if ([int]$response.StatusCode -ne 200) { throw "HTTP $($response.StatusCode)" }
        $item = Get-Item -LiteralPath $destination
        $report.files += [ordered]@{ name = $name; bytes = $item.Length; status = 'downloaded' }
    } catch {
        Remove-Item -LiteralPath $destination -ErrorAction SilentlyContinue
        $report.files += [ordered]@{ name = $name; status = 'unavailable'; httpStatus = (Get-StatusCode $_.Exception) }
    }
}

try {
    $packages = Get-Json "$base/api/app/packagemanager/packages" 15
    $installed = @($packages.InstalledPackages | Where-Object { $_.Name -eq 'Amugram' })
    if ($PackageFullName) {
        $app = $installed | Where-Object { $_.PackageFullName -eq $PackageFullName } | Select-Object -First 1
        if (!$app) { throw 'Requested package is not the installed Amugram package.' }
    } else {
        $app = $installed | Sort-Object { [int]$_.Version.Build }, { [int]$_.Version.Revision } -Descending | Select-Object -First 1
        if (!$app) { throw 'No installed Amugram package was returned.' }
    }
    $PackageFullName = [string]$app.PackageFullName
    $report.packageFullName = $PackageFullName
    $encoded = [Uri]::EscapeDataString($PackageFullName)

    try {
        $control = Get-Json "$base/api/debug/dump/usermode/crashcontrol?packageFullName=$encoded" 15
        $report.crashControl.status = 'ok'
        $report.crashControl.httpStatus = 200
        $report.crashControl.enabled = [bool]$control.CrashDumpEnabled
    } catch {
        $report.crashControl.httpStatus = Get-StatusCode $_.Exception
        $report.crashControl.status = if ($report.crashControl.httpStatus -in @(400, 404, 405, 501)) { 'unsupported' } else { 'unavailable' }
    }

    try {
        $dumps = Get-Json "$base/api/debug/dump/usermode/dumps" 20
        $selected = @($dumps.CrashDumps | Where-Object { $_.PackageFullName -eq $PackageFullName } |
            Where-Object { $_.FileName -match '^Amugram\.exe\.[0-9]+\.dmp$' -and [long]$_.FileSize -ge 0 -and [long]$_.FileSize -le 268435456 } |
            Select-Object -First 4)
        $report.dumpList.status = 'ok'
        $report.dumpList.httpStatus = 200
        $report.dumpList.packageDumps = @($selected | ForEach-Object {
            [ordered]@{ fileName = [string]$_.FileName; fileSize = [long]$_.FileSize; fileDate = [string]$_.FileDate }
        })
        foreach ($dump in $selected) {
            $file = [string]$dump.FileName
            Get-RemoteFile "$base/api/debug/dump/usermode/crashdump?packageFullName=$encoded&fileName=$([Uri]::EscapeDataString($file))" $file 120
        }
    } catch {
        $report.dumpList.httpStatus = Get-StatusCode $_.Exception
        $report.dumpList.status = if ($report.dumpList.httpStatus -in @(400, 404, 405, 501)) { 'unsupported' } else { 'unavailable' }
    }

    try {
        $fileList = Get-Json "$base/api/filesystem/apps/files?knownfolderid=LocalAppData&packagefullname=$encoded&path=%5CLocalState" 20
        $allowed = @('PortStartup.txt', 'PortLastUnhandled.txt', 'MiniAppTrace.txt',
            'MiniAppCycles.txt', 'MiniAppMemory.txt', 'MiniAppBridgeTrace.txt',
            'MiniAppNativeException.txt', 'MiniAppFirstChance.txt', 'MiniAppFatal.txt', 'MiniAppUnhandled.txt', 'MiniAppLifecycle.txt')
        foreach ($name in $allowed) {
            $entry = $fileList.Items | Where-Object { $_.Name -eq $name } | Select-Object -First 1
            if (!$entry -or [long]$entry.FileSize -lt 0 -or [long]$entry.FileSize -gt 4194304) { continue }
            $fileUri = "$base/api/filesystem/apps/file?knownfolderid=LocalAppData&packagefullname=$encoded&path=%5CLocalState&filename=$([Uri]::EscapeDataString($name))"
            Get-RemoteFile $fileUri $name
        }
    } catch {
        $report.errors += [ordered]@{ source = 'LocalState listing'; httpStatus = (Get-StatusCode $_.Exception) }
    }
} finally {
    $reportPath = Join-Path $run 'capture.json'
    [IO.File]::WriteAllText($reportPath, ($report | ConvertTo-Json -Depth 10), [Text.Encoding]::UTF8)
}
Write-Output $reportPath
