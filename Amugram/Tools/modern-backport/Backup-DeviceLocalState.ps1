[CmdletBinding()]
param(
    [string]$DevicePortalBaseUri = 'http://127.0.0.1:10080',
    [Parameter(Mandatory = $true)]
    [string]$PackageFullName,
    [Parameter(Mandatory = $true)]
    [string]$OutputDirectory,
    [System.Management.Automation.PSCredential]$Credential,
    [Parameter(Mandatory = $true)]
    [switch]$ConfirmAppStopped
)

$ErrorActionPreference = 'Stop'

# This is an operator assertion. Windows Mobile's Device Portal API does not expose a
# supported app-termination endpoint, so this script cannot independently prove that
# TDLib has stopped writing its database and WAL files.
if (-not $ConfirmAppStopped.IsPresent) {
    throw 'No Device Portal request was made. Fully stop Amugram, then rerun with -ConfirmAppStopped.'
}

if ([string]::IsNullOrWhiteSpace($PackageFullName) -or $PackageFullName -match '[*?\r\n]') {
    throw 'PackageFullName must be one exact package full name without wildcards or line breaks.'
}
if ([string]::IsNullOrWhiteSpace($OutputDirectory)) {
    throw 'OutputDirectory must be a non-empty host path.'
}

$baseUri = $null
if (-not [Uri]::TryCreate($DevicePortalBaseUri, [UriKind]::Absolute, [ref]$baseUri) -or
    $baseUri.Scheme -notin @('http', 'https') -or
    -not [string]::IsNullOrEmpty($baseUri.UserInfo) -or
    -not [string]::IsNullOrEmpty($baseUri.Query) -or
    -not [string]::IsNullOrEmpty($baseUri.Fragment)) {
    throw 'DevicePortalBaseUri must be an absolute HTTP(S) base URI without user info, query, or fragment.'
}
if ($Credential -and $baseUri.Scheme -ne 'https') {
    throw 'Credential is accepted only with HTTPS so the supplied password is not sent over cleartext HTTP.'
}

$destination = [IO.Path]::GetFullPath($OutputDirectory)
$parentDirectory = [IO.Path]::GetDirectoryName($destination)
if ([string]::IsNullOrWhiteSpace($parentDirectory)) {
    throw 'OutputDirectory must have a parent directory.'
}
if (Test-Path -LiteralPath $destination) {
    throw "OutputDirectory already exists; refusing to overwrite it: $destination"
}
if (-not (Test-Path -LiteralPath $parentDirectory -PathType Container)) {
    New-Item -ItemType Directory -Path $parentDirectory -Force | Out-Null
}

$base = $DevicePortalBaseUri.TrimEnd('/')
$stageName = '.{0}.partial.{1}' -f [IO.Path]::GetFileName($destination), [Guid]::NewGuid().ToString('N')
$stageDirectory = [IO.Path]::GetFullPath((Join-Path $parentDirectory $stageName))
$stagePrefix = $stageDirectory.TrimEnd([IO.Path]::DirectorySeparatorChar, [IO.Path]::AltDirectorySeparatorChar) + [IO.Path]::DirectorySeparatorChar

function ConvertTo-QueryValue([string]$Value) {
    return [Uri]::EscapeDataString($Value)
}

function Invoke-PortalGet([string]$Uri, [string]$OutFile) {
    $request = @{
        Uri = $Uri
        Method = 'Get'
        UseBasicParsing = $true
        TimeoutSec = 300
        ErrorAction = 'Stop'
    }
    if ($Credential) {
        $request.Credential = $Credential
    }
    if ($OutFile) {
        $request.OutFile = $OutFile
    }

    try {
        return Invoke-WebRequest @request
    } catch {
        throw "Device Portal GET failed for the requested resource. URI: $Uri. $($_.Exception.Message)"
    }
}

function Normalize-RemoteDirectory([string]$Path) {
    if ([string]::IsNullOrWhiteSpace($Path)) {
        throw 'Device Portal returned an empty directory path.'
    }
    $normalized = $Path.Replace('/', '\').TrimEnd('\')
    if (-not $normalized.StartsWith('\', [StringComparison]::Ordinal) -or
        $normalized -match '\\\\' -or
        $normalized -match '(^|\\)\.\.?($|\\)' -or
        $normalized -match '[\x00-\x1f]') {
        throw "Device Portal returned an unsafe directory path: $Path"
    }
    return $normalized
}

function Assert-SafeName([string]$Name, [string]$Kind) {
    if ([string]::IsNullOrWhiteSpace($Name) -or
        $Name -eq '.' -or $Name -eq '..' -or
        $Name -match '[\\/:*?"<>|\x00-\x1f]' -or
        $Name.EndsWith(' ') -or $Name.EndsWith('.')) {
        throw "Device Portal returned an unsafe $Kind name: '$Name'"
    }
    $stem = ($Name -split '\.', 2)[0]
    if ($stem -match '^(CON|PRN|AUX|NUL|COM[1-9]|LPT[1-9])$') {
        throw "Device Portal returned a Windows-reserved $Kind name: '$Name'"
    }
}

function Get-ChildRemotePath([string]$ParentPath, [string]$Name, [string]$SubPath) {
    if ([string]::IsNullOrWhiteSpace($SubPath)) {
        throw "Device Portal directory '$Name' did not include SubPath; refusing an ambiguous listing."
    }

    $sub = $SubPath.Replace('/', '\').TrimEnd('\')
    if ($sub -eq $Name) {
        return ($ParentPath.TrimEnd('\') + '\' + $Name)
    }

    $prefix = $ParentPath.TrimEnd('\') + '\'
    if (-not $sub.StartsWith($prefix, [StringComparison]::OrdinalIgnoreCase)) {
        throw "Device Portal returned a directory SubPath outside the requested folder: '$SubPath'"
    }
    $relative = $sub.Substring($prefix.Length)
    if ($relative -ne $Name -or $relative.Contains('\')) {
        throw "Device Portal returned an ambiguous directory SubPath: '$SubPath'"
    }
    return $sub
}

function Get-LocalOutputPath([string]$RelativePath) {
    $platformRelative = $RelativePath.Replace('/', [IO.Path]::DirectorySeparatorChar)
    $candidate = [IO.Path]::GetFullPath((Join-Path $stageDirectory $platformRelative))
    if (-not $candidate.StartsWith($stagePrefix, [StringComparison]::OrdinalIgnoreCase)) {
        throw "Resolved backup path escaped the staging directory: '$RelativePath'"
    }
    return $candidate
}

$manifestFileName = 'DeviceLocalStateBackup.manifest.json'
$manifestRelativePath = $manifestFileName
$directories = [Collections.Generic.Queue[object]]::new()
$directories.Enqueue([pscustomobject]@{ RemotePath = '\LocalState'; RelativePath = '' })
$visitedDirectories = [Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
$seenPaths = [Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
$fileRecords = [Collections.Generic.List[object]]::new()

try {
    New-Item -ItemType Directory -Path $stageDirectory -Force | Out-Null

    while ($directories.Count -gt 0) {
        $directory = $directories.Dequeue()
        $remoteDirectory = Normalize-RemoteDirectory $directory.RemotePath
        if (-not $visitedDirectories.Add($remoteDirectory)) {
            throw "Device Portal returned a duplicate or cyclic directory path: '$remoteDirectory'"
        }

        $listUri = '{0}/api/filesystem/apps/files?knownfolderid=LocalAppData&packagefullname={1}&path={2}' -f `
            $base, (ConvertTo-QueryValue $PackageFullName), (ConvertTo-QueryValue $remoteDirectory)
        $listResponse = Invoke-PortalGet -Uri $listUri -OutFile $null
        try {
            $listing = $listResponse.Content | ConvertFrom-Json -ErrorAction Stop
        } catch {
            throw "Device Portal returned invalid JSON while listing '$remoteDirectory': $($_.Exception.Message)"
        }
        if ($null -eq $listing -or $null -eq $listing.PSObject.Properties['Items']) {
            throw "Device Portal listing for '$remoteDirectory' has no Items array."
        }
        if ($null -eq $listing.Items) {
            throw "Device Portal listing for '$remoteDirectory' has a null Items value."
        }

        $items = @($listing.Items)
        $childNames = [Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
        foreach ($item in $items) {
            if ($null -eq $item -or $null -eq $item.PSObject.Properties['Name'] -or
                $null -eq $item.PSObject.Properties['Type']) {
                throw "Device Portal returned an incomplete item in '$remoteDirectory'."
            }
            $name = [string]$item.Name
            $type = 0
            if (-not [int]::TryParse([string]$item.Type, [ref]$type)) {
                throw "Device Portal returned an invalid item type for '$name' in '$remoteDirectory'."
            }
            # The observed Device Portal response uses Windows FileAttributes values:
            # Directory (16) and Archive (32). Unknown values are rejected as ambiguous.
            Assert-SafeName -Name $name -Kind 'file or directory'
            if (-not $childNames.Add($name)) {
                throw "Device Portal returned duplicate or case-ambiguous entries named '$name' in '$remoteDirectory'."
            }

            if ($null -ne $item.PSObject.Properties['CurrentDir'] -and
                -not [string]::IsNullOrWhiteSpace([string]$item.CurrentDir)) {
                $listedCurrentDirectory = Normalize-RemoteDirectory ([string]$item.CurrentDir)
                if (-not $listedCurrentDirectory.Equals($remoteDirectory, [StringComparison]::OrdinalIgnoreCase)) {
                    throw "Device Portal returned an item with CurrentDir '$listedCurrentDirectory' while listing '$remoteDirectory'."
                }
            }

            # Device Portal documents SubPath as present for folder entries, so use that
            # contract instead of depending on undocumented numeric Type enum values.
            $subPath = if ($null -ne $item.PSObject.Properties['SubPath']) { [string]$item.SubPath } else { '' }
            if (-not [string]::IsNullOrWhiteSpace($subPath)) {
                $childRemotePath = Normalize-RemoteDirectory (Get-ChildRemotePath $remoteDirectory $name $subPath)
                $childRelativePath = if ([string]::IsNullOrEmpty($directory.RelativePath)) { $name } else { $directory.RelativePath + '/' + $name }
                if (-not $seenPaths.Add($childRelativePath)) {
                    throw "Device Portal returned a duplicate path: '$childRelativePath'"
                }
                $directories.Enqueue([pscustomobject]@{ RemotePath = $childRemotePath; RelativePath = $childRelativePath })
                continue
            }

            if ($null -eq $item.PSObject.Properties['FileSize']) {
                throw "Device Portal did not provide FileSize for '$name' in '$remoteDirectory'."
            }
            $expectedSize = [long]0
            if (-not [long]::TryParse([string]$item.FileSize, [ref]$expectedSize) -or $expectedSize -lt 0) {
                throw "Device Portal returned an invalid FileSize for '$name' in '$remoteDirectory'."
            }
            $relativePath = if ([string]::IsNullOrEmpty($directory.RelativePath)) { $name } else { $directory.RelativePath + '/' + $name }
            if ($relativePath.Equals($manifestRelativePath, [StringComparison]::OrdinalIgnoreCase)) {
                throw "LocalState contains the reserved backup manifest name '$manifestRelativePath'."
            }
            if (-not $seenPaths.Add($relativePath)) {
                throw "Device Portal returned a duplicate path: '$relativePath'"
            }

            $localPath = Get-LocalOutputPath $relativePath
            $localParent = [IO.Path]::GetDirectoryName($localPath)
            New-Item -ItemType Directory -Path $localParent -Force | Out-Null

            $fileUri = '{0}/api/filesystem/apps/file?knownfolderid=LocalAppData&filename={1}&packagefullname={2}&path={3}' -f `
                $base, (ConvertTo-QueryValue $name), (ConvertTo-QueryValue $PackageFullName), (ConvertTo-QueryValue $remoteDirectory)
            Invoke-PortalGet -Uri $fileUri -OutFile $localPath | Out-Null

            $actualSize = (Get-Item -LiteralPath $localPath).Length
            if ($actualSize -ne $expectedSize) {
                throw "Downloaded byte count mismatch for '$relativePath': expected $expectedSize, got $actualSize."
            }
            $hash = (Get-FileHash -LiteralPath $localPath -Algorithm SHA256).Hash.ToLowerInvariant()
            $fileRecords.Add([pscustomobject]@{
                RelativePath = $relativePath
                SizeBytes = $actualSize
                SHA256 = $hash
            })
        }
    }

    # Re-open every completed host file and verify its size and digest before publishing the backup directory.
    foreach ($record in $fileRecords) {
        $localPath = Get-LocalOutputPath $record.RelativePath
        $actualSize = (Get-Item -LiteralPath $localPath).Length
        $actualHash = (Get-FileHash -LiteralPath $localPath -Algorithm SHA256).Hash.ToLowerInvariant()
        if ($actualSize -ne [long]$record.SizeBytes -or $actualHash -ne $record.SHA256) {
            throw "Final host verification failed for '$($record.RelativePath)'."
        }
    }

    $manifest = [pscustomobject]@{
        FormatVersion = 1
        PackageFullName = $PackageFullName
        BackupCreatedUtc = [DateTime]::UtcNow.ToString('o')
        OperatorAssertedAppStopped = $true
        Files = @($fileRecords.ToArray())
    }
    $manifestPath = Join-Path $stageDirectory $manifestFileName
    $manifestJson = $manifest | ConvertTo-Json -Depth 6
    [IO.File]::WriteAllText($manifestPath, $manifestJson, [Text.UTF8Encoding]::new($false))

    if (Test-Path -LiteralPath $destination) {
        throw "OutputDirectory appeared during backup; refusing to overwrite it: $destination"
    }
    Move-Item -LiteralPath $stageDirectory -Destination $destination -ErrorAction Stop

    [pscustomobject]@{
        OutputDirectory = $destination
        ManifestPath = Join-Path $destination $manifestFileName
        PackageFullName = $PackageFullName
        FileCount = $fileRecords.Count
        TotalBytes = ($fileRecords | Measure-Object -Property SizeBytes -Sum).Sum
        BackupCreatedUtc = $manifest.BackupCreatedUtc
    }
} catch {
    throw "LocalState backup did not complete. No device file was changed. Partial host files, if any, remain at '$stageDirectory'. $($_.Exception.Message)"
}

# Usage:
#   .\Backup-DeviceLocalState.ps1 -PackageFullName 'Publisher.App_version_arm__publisherid' `
#       -OutputDirectory 'E:\backups\amugram-before-tdlib' -ConfirmAppStopped
#
# A successful byte-for-byte host copy is not an atomic snapshot. The operator must stop
# Amugram first; this script does not use a Device Portal process-kill endpoint and cannot
# prove that the app is stopped. It never uploads, restores, renames, or deletes device data.
