[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
$scriptPath = Join-Path $PSScriptRoot 'Restore-DeviceLocalStateBackup.ps1'
if (-not (Test-Path -LiteralPath $scriptPath -PathType Leaf)) { throw "Restore script is missing: $scriptPath" }

$testRoot = Join-Path ([IO.Path]::GetTempPath()) ('AmugramLocalStateRestoreTest-' + [Guid]::NewGuid().ToString('N'))
$backup = Join-Path $testRoot 'backup'
$target = Join-Path $testRoot 'disposable-LocalState'
New-Item -ItemType Directory -Path $backup,$target -Force | Out-Null

function Write-TestManifest([string]$Directory, [object[]]$Files) {
    $manifest = [pscustomobject]@{
        FormatVersion = 1
        PackageFullName = 'SwellLobster338.Amugram_26.12.6107.84_arm__5y8gw2zkhyjkg'
        BackupCreatedUtc = [DateTime]::UtcNow.ToString('o')
        OperatorAssertedAppStopped = $true
        Files = @($Files)
    }
    [IO.File]::WriteAllText((Join-Path $Directory 'DeviceLocalStateBackup.manifest.json'), ($manifest | ConvertTo-Json -Depth 6), [Text.UTF8Encoding]::new($false))
}

function New-Record([string]$RelativePath, [byte[]]$Bytes) {
    $source = Join-Path $backup ($RelativePath.Replace('/', [IO.Path]::DirectorySeparatorChar))
    New-Item -ItemType Directory -Path (Split-Path -Parent $source) -Force | Out-Null
    [IO.File]::WriteAllBytes($source, $Bytes)
    return [pscustomobject]@{
        RelativePath = $RelativePath
        SizeBytes = $Bytes.Length
        SHA256 = [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($Bytes)).ToLowerInvariant()
    }
}

try {
    $rootBytes = [byte[]](0x7B,0x22,0x76,0x22,0x3A,0x32,0x7D,0x0A)
    $nestedBytes = [byte[]](0x00,0x01,0xFE,0xFF)
    $records = @(
        (New-Record 'prefs.json' $rootBytes),
        (New-Record 'cache/nested/item.bin' $nestedBytes)
    )
    Write-TestManifest $backup $records

    $existing = Join-Path $target 'prefs.json'
    [IO.File]::WriteAllText($existing, 'keep-until-confirmed')
    $sentinel = Join-Path $target 'unlisted-user-file.txt'
    [IO.File]::WriteAllText($sentinel, 'preserve-this-file')
    New-Item -ItemType Directory -Path (Join-Path $target 'cache') -Force | Out-Null

    $noConfirmationRejected = $false
    try { & $scriptPath -BackupDirectory $backup -TargetDirectory $target | Out-Null }
    catch { $noConfirmationRejected = $true }
    if (-not $noConfirmationRejected) { throw 'Restore unexpectedly accepted a run without -ConfirmTargetDisposable.' }
    if ([IO.File]::ReadAllText($existing) -ne 'keep-until-confirmed') { throw 'Restore changed a file before target confirmation.' }
    if (-not (Test-Path -LiteralPath (Join-Path $target 'cache') -PathType Container)) { throw 'Restore removed a pre-existing directory before confirmation.' }

    $overwriteGateRejected = $false
    try { & $scriptPath -BackupDirectory $backup -TargetDirectory $target -ConfirmTargetDisposable | Out-Null }
    catch { $overwriteGateRejected = $true }
    if (-not $overwriteGateRejected) { throw 'Restore unexpectedly overwrote an existing file without -OverwriteExistingFiles.' }

    $result = & $scriptPath -BackupDirectory $backup -TargetDirectory $target -ConfirmTargetDisposable -OverwriteExistingFiles
    if ([int]$result.RestoredFileCount -ne 2 -or -not $result.OverwroteExistingFiles) { throw 'Restore returned an unexpected summary.' }
    if ([Convert]::ToHexString([IO.File]::ReadAllBytes($existing)) -ne [Convert]::ToHexString($rootBytes)) { throw 'Existing root file was not restored byte-for-byte.' }
    if ([Convert]::ToHexString([IO.File]::ReadAllBytes((Join-Path $target 'cache/nested/item.bin'))) -ne [Convert]::ToHexString($nestedBytes)) { throw 'Nested file was not restored byte-for-byte into pre-existing directories.' }
    if ([IO.File]::ReadAllText($sentinel) -ne 'preserve-this-file') { throw 'Restore changed an unlisted pre-existing file.' }

    $badBackup = Join-Path $testRoot 'bad-backup'
    Copy-Item -LiteralPath $backup -Destination $badBackup -Recurse
    [IO.File]::WriteAllText((Join-Path $badBackup 'prefs.json'), 'tampered')
    $untouchedTarget = Join-Path $testRoot 'rejected-LocalState'
    New-Item -ItemType Directory -Path $untouchedTarget -Force | Out-Null
    $untouchedSentinel = Join-Path $untouchedTarget 'sentinel.txt'
    [IO.File]::WriteAllText($untouchedSentinel, 'unchanged')
    $corruptRejected = $false
    try { & $scriptPath -BackupDirectory $badBackup -TargetDirectory $untouchedTarget -ConfirmTargetDisposable | Out-Null }
    catch { $corruptRejected = $true }
    if (-not $corruptRejected) { throw 'Restore unexpectedly accepted a backup with a digest mismatch.' }
    if ([IO.File]::ReadAllText($untouchedSentinel) -ne 'unchanged' -or (Test-Path -LiteralPath (Join-Path $untouchedTarget 'prefs.json'))) { throw 'Restore wrote target files before validating every backup payload.' }

    $traversalBackup = Join-Path $testRoot 'traversal-backup'
    New-Item -ItemType Directory -Path $traversalBackup -Force | Out-Null
    Write-TestManifest $traversalBackup @([pscustomobject]@{ RelativePath='../outside.txt'; SizeBytes=0; SHA256=('0' * 64) })
    $traversalRejected = $false
    try { & $scriptPath -BackupDirectory $traversalBackup -TargetDirectory $untouchedTarget -ConfirmTargetDisposable | Out-Null }
    catch { $traversalRejected = $true }
    if (-not $traversalRejected) { throw 'Restore unexpectedly accepted a traversal manifest path.' }

    $conflictBackup = Join-Path $testRoot 'path-conflict-backup'
    New-Item -ItemType Directory -Path $conflictBackup -Force | Out-Null
    $conflictBytes = [byte[]](0x41)
    [IO.File]::WriteAllBytes((Join-Path $conflictBackup 'prefs.json'), $conflictBytes)
    $conflictHash = [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($conflictBytes)).ToLowerInvariant()
    $conflictRecords = @(
        [pscustomobject]@{ RelativePath='prefs.json'; SizeBytes=1; SHA256=$conflictHash },
        [pscustomobject]@{ RelativePath='prefs.json/child.bin'; SizeBytes=0; SHA256=('0' * 64) }
    )
    Write-TestManifest $conflictBackup $conflictRecords
    $prefixConflictRejected = $false
    try { & $scriptPath -BackupDirectory $conflictBackup -TargetDirectory $untouchedTarget -ConfirmTargetDisposable | Out-Null }
    catch { $prefixConflictRejected = $true }
    if (-not $prefixConflictRejected) { throw 'Restore unexpectedly accepted a manifest file/directory path conflict.' }

    Write-Output 'PASS: disposable LocalState restore verified manifest hashes before writes, explicit confirmation, overwrite gate, existing directories, preservation of unlisted files, and unsafe path rejection.'
}
finally {
    Remove-Item -LiteralPath $testRoot -Recurse -Force -ErrorAction SilentlyContinue
}
