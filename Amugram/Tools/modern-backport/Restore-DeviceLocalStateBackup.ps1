[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$BackupDirectory,
    [Parameter(Mandatory = $true)]
    [string]$TargetDirectory,
    [switch]$ConfirmTargetDisposable,
    [switch]$OverwriteExistingFiles
)

$ErrorActionPreference = 'Stop'

if (-not $ConfirmTargetDisposable.IsPresent) {
    throw 'No file was written. Verify that TargetDirectory is a disposable LocalState copy, then rerun with -ConfirmTargetDisposable.'
}

$backupRoot = [IO.Path]::GetFullPath($BackupDirectory)
$targetRoot = [IO.Path]::GetFullPath($TargetDirectory)
if ($backupRoot.Length -gt [IO.Path]::GetPathRoot($backupRoot).Length) { $backupRoot = $backupRoot.TrimEnd([IO.Path]::DirectorySeparatorChar, [IO.Path]::AltDirectorySeparatorChar) }
if ($targetRoot.Length -gt [IO.Path]::GetPathRoot($targetRoot).Length) { $targetRoot = $targetRoot.TrimEnd([IO.Path]::DirectorySeparatorChar, [IO.Path]::AltDirectorySeparatorChar) }
if (-not (Test-Path -LiteralPath $backupRoot -PathType Container)) { throw "BackupDirectory does not exist: $backupRoot" }
if (-not (Test-Path -LiteralPath $targetRoot -PathType Container)) { throw "TargetDirectory must already exist: $targetRoot" }
if ([string]::Equals($backupRoot, [IO.Path]::GetPathRoot($backupRoot), [StringComparison]::OrdinalIgnoreCase) -or
    [string]::Equals($targetRoot, [IO.Path]::GetPathRoot($targetRoot), [StringComparison]::OrdinalIgnoreCase)) {
    throw 'BackupDirectory and TargetDirectory must be below a filesystem root.'
}
$backupPrefix = if ($backupRoot.EndsWith([IO.Path]::DirectorySeparatorChar)) { $backupRoot } else { $backupRoot + [IO.Path]::DirectorySeparatorChar }
$targetPrefix = if ($targetRoot.EndsWith([IO.Path]::DirectorySeparatorChar)) { $targetRoot } else { $targetRoot + [IO.Path]::DirectorySeparatorChar }
if ([string]::Equals($backupRoot, $targetRoot, [StringComparison]::OrdinalIgnoreCase) -or
    $targetRoot.StartsWith($backupPrefix, [StringComparison]::OrdinalIgnoreCase) -or
    $backupRoot.StartsWith($targetPrefix, [StringComparison]::OrdinalIgnoreCase)) {
    throw 'BackupDirectory and TargetDirectory must be separate trees.'
}

function Assert-NotReparsePoint([string]$Path) {
    $item = Get-Item -LiteralPath $Path -Force -ErrorAction Stop
    if (($item.Attributes -band [IO.FileAttributes]::ReparsePoint) -ne 0) {
        throw "Reparse points are not allowed in backup or target paths: $Path"
    }
}

function Assert-SafeRelativePath([string]$RelativePath) {
    if ([string]::IsNullOrWhiteSpace($RelativePath) -or $RelativePath.Contains('\') -or
        [IO.Path]::IsPathRooted($RelativePath) -or $RelativePath -match '(^|/)\.\.?(/|$)' -or
        $RelativePath -match '[\:*?"<>|\x00-\x1f]') {
        throw "Unsafe backup manifest path: '$RelativePath'"
    }
    $segments = $RelativePath.Split('/')
    foreach ($segment in $segments) {
        if ([string]::IsNullOrWhiteSpace($segment) -or $segment.EndsWith(' ') -or $segment.EndsWith('.') -or
            (($segment -split '\.', 2)[0]) -match '^(CON|PRN|AUX|NUL|COM[1-9]|LPT[1-9])$') {
            throw "Unsafe backup manifest path segment: '$segment'"
        }
    }
}

Assert-NotReparsePoint $backupRoot
Assert-NotReparsePoint $targetRoot
foreach ($rootPath in @($backupRoot,$targetRoot)) {
    $parentPath = [IO.Path]::GetDirectoryName($rootPath)
    while ($parentPath) {
        if (Test-Path -LiteralPath $parentPath) { Assert-NotReparsePoint $parentPath }
        $nextParent = [IO.Path]::GetDirectoryName($parentPath)
        if (-not $nextParent -or [string]::Equals($nextParent, $parentPath, [StringComparison]::OrdinalIgnoreCase)) { break }
        $parentPath = $nextParent
    }
}
$manifestPath = Join-Path $backupRoot 'DeviceLocalStateBackup.manifest.json'
if (-not (Test-Path -LiteralPath $manifestPath -PathType Leaf)) { throw 'Backup manifest is missing.' }
Assert-NotReparsePoint $manifestPath

try { $manifest = Get-Content -LiteralPath $manifestPath -Raw -Encoding UTF8 | ConvertFrom-Json -ErrorAction Stop }
catch { throw "Backup manifest is invalid JSON: $($_.Exception.Message)" }
if ([int]$manifest.FormatVersion -ne 1 -or $null -eq $manifest.Files) { throw 'Unsupported or incomplete backup manifest.' }

$records = @($manifest.Files)
$seen = [Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
$fileAncestors = [Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
$expectedPaths = [Collections.Generic.List[object]]::new()
foreach ($record in $records) {
    $relative = [string]$record.RelativePath
    Assert-SafeRelativePath $relative
    if (-not $seen.Add($relative)) { throw "Duplicate or case-ambiguous backup manifest path: '$relative'" }
    if ($fileAncestors.Contains($relative)) { throw "Backup manifest has a file/directory path conflict at '$relative'." }
    $segments = $relative.Split('/')
    for ($i = 1; $i -lt $segments.Length; $i++) {
        $ancestor = [string]::Join('/', $segments[0..($i - 1)])
        if ($seen.Contains($ancestor)) { throw "Backup manifest has a file/directory path conflict at '$ancestor'." }
        [void]$fileAncestors.Add($ancestor)
    }
    if ($relative.Equals('DeviceLocalStateBackup.manifest.json', [StringComparison]::OrdinalIgnoreCase)) { throw 'Manifest cannot list itself as a payload file.' }
    $size = [long]0
    if (-not [long]::TryParse([string]$record.SizeBytes, [ref]$size) -or $size -lt 0) { throw "Invalid file size for '$relative'." }
    $hash = [string]$record.SHA256
    if ($hash -notmatch '^[0-9a-fA-F]{64}$') { throw "Invalid SHA256 for '$relative'." }

    $sourcePath = [IO.Path]::GetFullPath((Join-Path $backupRoot ($relative.Replace('/', [IO.Path]::DirectorySeparatorChar))))
    if (-not $sourcePath.StartsWith($backupPrefix, [StringComparison]::OrdinalIgnoreCase) -or
        -not (Test-Path -LiteralPath $sourcePath -PathType Leaf)) {
        throw "Backup payload is missing or resolves outside the backup directory: '$relative'"
    }
    Assert-NotReparsePoint $sourcePath
    $sourceParent = [IO.Path]::GetDirectoryName($sourcePath)
    while ($sourceParent -and $sourceParent.StartsWith($backupPrefix, [StringComparison]::OrdinalIgnoreCase)) {
        Assert-NotReparsePoint $sourceParent
        $sourceParent = [IO.Path]::GetDirectoryName($sourceParent)
    }
    $source = Get-Item -LiteralPath $sourcePath -Force
    if ([long]$source.Length -ne $size) { throw "Backup byte count mismatch for '$relative'." }
    $actualHash = (Get-FileHash -LiteralPath $sourcePath -Algorithm SHA256).Hash
    if (-not [string]::Equals($actualHash, $hash, [StringComparison]::OrdinalIgnoreCase)) { throw "Backup SHA256 mismatch for '$relative'." }

    $targetPath = [IO.Path]::GetFullPath((Join-Path $targetRoot ($relative.Replace('/', [IO.Path]::DirectorySeparatorChar))))
    if (-not $targetPath.StartsWith($targetPrefix, [StringComparison]::OrdinalIgnoreCase)) { throw "Target path escaped disposable LocalState: '$relative'" }

    $parent = [IO.Path]::GetDirectoryName($targetPath)
    while ($parent -and $parent.StartsWith($targetPrefix, [StringComparison]::OrdinalIgnoreCase) -and (Test-Path -LiteralPath $parent)) {
        Assert-NotReparsePoint $parent
        if (-not (Test-Path -LiteralPath $parent -PathType Container)) { throw "Target parent is not a directory: $parent" }
        $parent = [IO.Path]::GetDirectoryName($parent)
    }
    if (Test-Path -LiteralPath $targetPath) {
        Assert-NotReparsePoint $targetPath
        if (-not (Test-Path -LiteralPath $targetPath -PathType Leaf)) { throw "Target path is an existing directory: '$relative'" }
        if (-not $OverwriteExistingFiles.IsPresent) { throw "Target file already exists; pass -OverwriteExistingFiles only for a disposable target: '$relative'" }
    }
    $expectedPaths.Add([pscustomobject]@{ RelativePath=$relative; SourcePath=$sourcePath; TargetPath=$targetPath; SizeBytes=$size; SHA256=$hash.ToLowerInvariant() })
}

# All backup bytes and all target conflicts are checked before the first write.
foreach ($entry in $expectedPaths) {
    $parent = [IO.Path]::GetDirectoryName($entry.TargetPath)
    if (-not (Test-Path -LiteralPath $parent -PathType Container)) { New-Item -ItemType Directory -Path $parent -Force | Out-Null }
    $temporary = Join-Path $parent ('.amugram-restore-' + [Guid]::NewGuid().ToString('N') + '.tmp')
    try {
        [IO.File]::Copy($entry.SourcePath, $temporary, $false)
        $copiedHash = (Get-FileHash -LiteralPath $temporary -Algorithm SHA256).Hash
        if ((Get-Item -LiteralPath $temporary).Length -ne $entry.SizeBytes -or
            -not [string]::Equals($copiedHash, $entry.SHA256, [StringComparison]::OrdinalIgnoreCase)) {
            throw "Staged restore verification failed for '$($entry.RelativePath)'."
        }
        if (Test-Path -LiteralPath $entry.TargetPath) { Move-Item -LiteralPath $temporary -Destination $entry.TargetPath -Force }
        else { Move-Item -LiteralPath $temporary -Destination $entry.TargetPath }
    }
    finally {
        if (Test-Path -LiteralPath $temporary) { Remove-Item -LiteralPath $temporary -Force }
    }
}

[pscustomobject]@{
    BackupPackageFullName = [string]$manifest.PackageFullName
    TargetDirectory = $targetRoot
    RestoredFileCount = $expectedPaths.Count
    OverwroteExistingFiles = $OverwriteExistingFiles.IsPresent
}
