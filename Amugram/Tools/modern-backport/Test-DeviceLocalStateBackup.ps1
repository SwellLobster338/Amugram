[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
$scriptPath = Join-Path $PSScriptRoot 'Backup-DeviceLocalState.ps1'
$restoreScriptPath = Join-Path $PSScriptRoot 'Restore-DeviceLocalStateBackup.ps1'
if (-not (Test-Path -LiteralPath $scriptPath)) {
    throw "Backup script is not present yet: $scriptPath"
}
if (-not (Test-Path -LiteralPath $restoreScriptPath)) {
    throw "Restore script is not present yet: $restoreScriptPath"
}

# Keep the mock isolated to loopback. The job serves only two synthetic files.
$portProbe = [Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback, 0)
$portProbe.Start()
$port = ([Net.IPEndPoint]$portProbe.LocalEndpoint).Port
$portProbe.Stop()
$baseUri = "http://127.0.0.1:$port"
$testRoot = Join-Path ([IO.Path]::GetTempPath()) ('AmugramLocalStateBackupTest-' + [guid]::NewGuid().ToString('N'))
$outputDir = Join-Path $testRoot 'backup'
$requestLog = Join-Path $testRoot 'requests.txt'
New-Item -ItemType Directory -Path $testRoot -Force | Out-Null

$job = Start-Job -ArgumentList $baseUri, $requestLog -ScriptBlock {
    param($listenUri, $logPath)
    $ErrorActionPreference = 'Stop'
    $listener = [Net.HttpListener]::new()
    $listener.Prefixes.Add($listenUri.TrimEnd('/') + '/')
    $listener.Start()
    try {
        while ($listener.IsListening) {
            $context = $listener.GetContext()
            $request = $context.Request
            [IO.File]::AppendAllText($logPath, $request.HttpMethod + ' ' + $request.RawUrl + [Environment]::NewLine)
            if ($request.Url.AbsolutePath -eq '/__stop') {
                $context.Response.StatusCode = 200
                $context.Response.Close()
                break
            }
            $query = [Web.HttpUtility]::ParseQueryString($request.Url.Query)
            $status = 200
            $bytes = [byte[]]@()
            $contentType = 'application/json; charset=utf-8'
            if ($request.HttpMethod -ne 'GET') {
                $status = 405
                $bytes = [Text.Encoding]::UTF8.GetBytes('{"error":"method"}')
            }
            elseif ($request.Url.AbsolutePath -eq '/api/filesystem/apps/files') {
                $dir = [string]$query['path']
                if ($query['packagefullname'] -eq 'escape-test' -and ($dir -eq '\LocalState' -or $dir -eq '/LocalState' -or $dir -eq 'LocalState')) {
                    $json = '{"Items":[{"CurrentDir":"\\LocalState","Name":"..\\outside.txt","FileSize":4,"Type":0}]}'
                }
                elseif ($query['packagefullname'] -eq 'duplicate-test' -and ($dir -eq '\LocalState' -or $dir -eq '/LocalState' -or $dir -eq 'LocalState')) {
                    $json = '{"Items":[{"CurrentDir":"\\LocalState","Name":"prefs.json","FileSize":3,"Type":0},{"CurrentDir":"\\LocalState","Name":"PREFS.JSON","FileSize":3,"Type":0}]}'
                }
                elseif ($query['packagefullname'] -eq 'size-test' -and ($dir -eq '\LocalState' -or $dir -eq '/LocalState' -or $dir -eq 'LocalState')) {
                    $json = '{"Items":[{"CurrentDir":"\\LocalState","Name":"prefs.json","FileSize":4,"Type":0}]}'
                }
                elseif ($dir -eq '\LocalState' -or $dir -eq '/LocalState' -or $dir -eq 'LocalState') {
                    $json = '{"Items":[{"CurrentDir":"\\LocalState","Name":"prefs.json","FileSize":3,"Type":0},{"CurrentDir":"\\LocalState","Name":"cache","SubPath":"cache","Type":1}]}'
                }
                elseif ($dir -eq '\LocalState\cache' -or $dir -eq '/LocalState/cache' -or $dir -eq 'LocalState/cache') {
                    $json = '{"Items":[{"CurrentDir":"\\LocalState\\cache","Name":"item.bin","FileSize":4,"Type":0}]}'
                }
                elseif ($dir -match 'escape|\.\.') {
                    $json = '{"Items":[{"CurrentDir":"\\LocalState","Name":"..\\outside.txt","FileSize":4,"Type":0}]}'
                }
                else {
                    $json = '{"Items":[]}'
                }
                $bytes = [Text.Encoding]::UTF8.GetBytes($json)
            }
            elseif ($request.Url.AbsolutePath -eq '/api/filesystem/apps/file') {
                $name = [string]$query['filename']
                $dir = [string]$query['path']
                $contentType = 'application/octet-stream'
                if ($name -eq 'prefs.json') { $bytes = [byte[]](0x7B,0x7D,0x0A) }
                elseif ($name -eq 'item.bin') { $bytes = [byte[]](0x00,0x01,0xFE,0xFF) }
                else { $status = 404; $bytes = [Text.Encoding]::UTF8.GetBytes('not found') }
            }
            else {
                $status = 404
                $bytes = [Text.Encoding]::UTF8.GetBytes('not found')
            }
            $context.Response.StatusCode = $status
            $context.Response.ContentType = $contentType
            $context.Response.ContentLength64 = $bytes.Length
            $context.Response.OutputStream.Write($bytes, 0, $bytes.Length)
            $context.Response.Close()
        }
    }
    finally { $listener.Close() }
}

try {
    $ready = $false
    for ($i = 0; $i -lt 50; $i++) {
        if ($job.State -eq 'Running') { $ready = $true; break }
        if ($job.State -in @('Failed','Stopped','Completed')) { break }
        Start-Sleep -Milliseconds 100
    }
    if (-not $ready) { throw 'Mock Device Portal listener did not start.' }

    $package = 'SwellLobster338.Amugram_26.12.6107.84_arm__5y8gw2zkhyjkg'

    # Missing confirmation must fail before contacting even the local mock.
    $missingConfirmationFailed = $false
    try {
        & $scriptPath -DevicePortalBaseUri $baseUri -PackageFullName $package -OutputDirectory $outputDir
    }
    catch { $missingConfirmationFailed = $true }
    if (-not $missingConfirmationFailed) { throw 'Backup unexpectedly accepted a run without -ConfirmAppStopped.' }
    Start-Sleep -Milliseconds 200
    if (Test-Path -LiteralPath $requestLog) { throw 'The backup made an HTTP request before -ConfirmAppStopped was supplied.' }
    if (Test-Path -LiteralPath $outputDir) { throw 'The backup created host output before -ConfirmAppStopped was supplied.' }

    & $scriptPath -DevicePortalBaseUri $baseUri -PackageFullName $package -OutputDirectory $outputDir -ConfirmAppStopped

    $rootBytes = [IO.File]::ReadAllBytes((Join-Path $outputDir 'prefs.json'))
    $nestedBytes = [IO.File]::ReadAllBytes((Join-Path $outputDir 'cache\item.bin'))
    if ([Convert]::ToHexString($rootBytes) -ne '7B7D0A') { throw 'Root file bytes changed during download.' }
    if ([Convert]::ToHexString($nestedBytes) -ne '0001FEFF') { throw 'Nested file bytes changed during download.' }

    $manifestPath = Join-Path $outputDir 'DeviceLocalStateBackup.manifest.json'
    if (-not (Test-Path -LiteralPath $manifestPath)) { throw 'Backup manifest.json was not created.' }
    $manifest = Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json
    $entries = @($manifest.Files)
    if ($entries.Count -ne 2) { throw "Manifest contains $($entries.Count) files; expected 2." }
    foreach ($entry in $entries) {
        $relative = [string]$entry.RelativePath
        if ([IO.Path]::IsPathRooted($relative) -or $relative -match '(^|[\\/])\.\.([\\/]|$)') { throw "Unsafe manifest path: $relative" }
        $local = Join-Path $outputDir ($relative -replace '/', '\\')
        $actual = [IO.File]::ReadAllBytes($local)
        $hash = [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($actual))
        if ([int64]$entry.SizeBytes -ne $actual.Length) { throw "Manifest length mismatch for $relative." }
        if (-not [string]::Equals([string]$entry.SHA256, $hash, [StringComparison]::OrdinalIgnoreCase)) { throw "Manifest SHA256 mismatch for $relative." }
    }

    # Exercise the actual backup manifest against a separate, disposable LocalState copy.
    $restoreTarget = Join-Path $testRoot 'disposable-LocalState'
    New-Item -ItemType Directory -Path (Join-Path $restoreTarget 'cache') -Force | Out-Null
    $existingRootFile = Join-Path $restoreTarget 'prefs.json'
    [IO.File]::WriteAllText($existingRootFile, 'old-state')
    $sentinel = Join-Path $restoreTarget 'not-in-backup.txt'
    [IO.File]::WriteAllText($sentinel, 'preserve')
    $restoreConfirmationRejected = $false
    try { & $restoreScriptPath -BackupDirectory $outputDir -TargetDirectory $restoreTarget -OverwriteExistingFiles | Out-Null }
    catch { $restoreConfirmationRejected = $true }
    if (-not $restoreConfirmationRejected) { throw 'Restore unexpectedly accepted a run without -ConfirmTargetDisposable.' }
    $restoreResult = & $restoreScriptPath -BackupDirectory $outputDir -TargetDirectory $restoreTarget -ConfirmTargetDisposable -OverwriteExistingFiles
    if ([int]$restoreResult.RestoredFileCount -ne 2) { throw 'Integrated restore did not restore both files.' }
    if ([Convert]::ToHexString([IO.File]::ReadAllBytes($existingRootFile)) -ne '7B7D0A') { throw 'Integrated restore did not replace the root file with its backup bytes.' }
    if ([Convert]::ToHexString([IO.File]::ReadAllBytes((Join-Path $restoreTarget 'cache\item.bin'))) -ne '0001FEFF') { throw 'Integrated restore did not restore nested bytes into an existing directory.' }
    if ([IO.File]::ReadAllText($sentinel) -ne 'preserve') { throw 'Integrated restore changed an unlisted target file.' }

    # A hostile listing may never write outside the output tree.
    Remove-Item -LiteralPath $outputDir -Recurse -Force
    New-Item -ItemType Directory -Path $outputDir -Force | Out-Null
    $escapePackage = 'escape-test'
    $traversalRejected = $false
    try { & $scriptPath -DevicePortalBaseUri $baseUri -PackageFullName $escapePackage -OutputDirectory $outputDir -ConfirmAppStopped }
    catch { $traversalRejected = $true }
    if (-not $traversalRejected) { throw 'Backup unexpectedly accepted a path-traversal listing.' }
    $outside = Join-Path $testRoot 'outside.txt'
    if (Test-Path -LiteralPath $outside) { throw 'Path traversal wrote outside the backup directory.' }

    foreach ($case in @(@{ Package = 'duplicate-test'; Label = 'duplicate/case-ambiguous entries' }, @{ Package = 'size-test'; Label = 'incorrect advertised byte count' })) {
        $rejected = $false
        try { & $scriptPath -DevicePortalBaseUri $baseUri -PackageFullName $case.Package -OutputDirectory (Join-Path $testRoot ('failed-' + $case.Package)) -ConfirmAppStopped }
        catch { $rejected = $true }
        if (-not $rejected) { throw "Backup unexpectedly accepted $($case.Label)." }
    }
    Write-Output 'PASS: Device LocalState backup/restore mocks checked stopped-app and disposable-target gates, nested bytes and hashes, existing-directory restore, unlisted-file preservation, path traversal, duplicate names and advertised-size mismatch.'
}
finally {
    try { Invoke-WebRequest -Uri ($baseUri + '/__stop') -TimeoutSec 2 -UseBasicParsing -ErrorAction SilentlyContinue | Out-Null } catch { }
    if ($job) { Wait-Job -Job $job -Timeout 3 -ErrorAction SilentlyContinue | Out-Null; Stop-Job -Job $job -ErrorAction SilentlyContinue; Remove-Job -Job $job -Force -ErrorAction SilentlyContinue }
    Remove-Item -LiteralPath $testRoot -Recurse -Force -ErrorAction SilentlyContinue
}
