param(
    [string]$BundlePath,
    [switch]$CoreOnly,
    [ValidateSet('ARM','x64')][string]$Architecture = 'ARM'
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem

if ([string]::IsNullOrWhiteSpace($BundlePath)) {
    $BundlePath = Join-Path $PSScriptRoot '../../Amugram/AppPackages/Amugram_26.10.6012.335_Debug_Test/Amugram_26.10.6012.335_arm_Debug.appxbundle'
}
$BundlePath = (Resolve-Path -LiteralPath $BundlePath).Path

$blockMapNamespace = 'http://schemas.microsoft.com/appx/2010/blockmap'
$blockMapNamespaceManager = $null

function Read-ZipEntryText([System.IO.Compression.ZipArchiveEntry]$entry) {
    $stream = $entry.Open()
    try {
        $reader = [System.IO.StreamReader]::new($stream, [System.Text.Encoding]::UTF8, $true)
        try { return $reader.ReadToEnd() }
        finally { $reader.Dispose() }
    }
    finally { $stream.Dispose() }
}

function Read-LocalHeader([System.IO.Stream]$archiveStream, [System.IO.Compression.ZipArchiveEntry]$entry) {
    $offsetField = $entry.GetType().GetField('_offsetOfLocalHeader', [Reflection.BindingFlags]'Instance,NonPublic')
    if ($offsetField -eq $null) {
        throw "Cannot inspect ZIP local-header offset for $($entry.FullName); this PowerShell/.NET runtime is unsupported by this focused validator."
    }

    $offset = [int64]$offsetField.GetValue($entry)
    $savedPosition = $archiveStream.Position
    $reader = $null
    try {
        $archiveStream.Seek($offset, [IO.SeekOrigin]::Begin) | Out-Null
        $reader = [IO.BinaryReader]::new($archiveStream, [Text.Encoding]::UTF8, $true)
        $header = $reader.ReadBytes(30)
        if ($header.Length -ne 30 -or [BitConverter]::ToUInt32($header, 0) -ne 0x04034b50) {
            throw "Invalid local ZIP header for $($entry.FullName)."
        }

        $flags = [BitConverter]::ToUInt16($header, 6)
        $nameLength = [BitConverter]::ToUInt16($header, 26)
        $extraLength = [BitConverter]::ToUInt16($header, 28)
        $nameBytes = $reader.ReadBytes($nameLength)
        $extraBytes = $reader.ReadBytes($extraLength)
        if ($nameBytes.Length -ne $nameLength -or $extraBytes.Length -ne $extraLength) {
            throw "Truncated local ZIP header for $($entry.FullName)."
        }

        $encoding = if (($flags -band 0x0800) -ne 0) { [Text.Encoding]::UTF8 } else { [Text.Encoding]::ASCII }
        $localName = $encoding.GetString($nameBytes).Replace('\', '/')
        return [pscustomobject]@{
            Offset = $offset
            Size = 30 + $nameLength + $extraLength
            Name = $localName
        }
    }
    finally {
        if ($reader -ne $null) { $reader.Dispose() }
        $archiveStream.Seek($savedPosition, [IO.SeekOrigin]::Begin) | Out-Null
    }
}

function Validate-BlockMap(
    [System.IO.Compression.ZipArchive]$archive,
    [System.IO.Stream]$archiveStream,
    [string]$label,
    [switch]$RequireAllPayloadFiles,
    [switch]$RequireBundleManifestOnly
) {
    $entryByName = @{}
    foreach ($entry in $archive.Entries) {
        $name = $entry.FullName.Replace('\', '/')
        if ($entryByName.ContainsKey($name)) { throw "Duplicate ZIP entry in $label`: $name" }
        $entryByName[$name] = $entry
    }

    if (-not $entryByName.ContainsKey('AppxBlockMap.xml')) {
        throw "AppxBlockMap.xml is missing from $label."
    }

    [xml]$map = Read-ZipEntryText $entryByName['AppxBlockMap.xml']
    $ns = [Xml.XmlNamespaceManager]::new($map.NameTable)
    $ns.AddNamespace('bm', $blockMapNamespace)
    $root = $map.SelectSingleNode('/bm:BlockMap', $ns)
    if ($root -eq $null) { throw "Invalid block-map XML in $label." }
    if ($root.GetAttribute('HashMethod') -ne 'http://www.w3.org/2001/04/xmlenc#sha256') {
        throw "Unsupported block-map hash method in $label`: $($root.GetAttribute('HashMethod'))"
    }

    $files = @($map.SelectNodes('/bm:BlockMap/bm:File', $ns))
    if ($files.Count -eq 0) { throw "Block map in $label contains no files." }
    if ($RequireBundleManifestOnly) {
        if ($files.Count -ne 1 -or $files[0].GetAttribute('Name').Replace('\', '/') -ne 'AppxMetadata/AppxBundleManifest.xml') {
            throw "Unexpected outer bundle block-map file list in $label."
        }
    }

    $mapped = @{}
    $verifiedBlocks = 0
    $verifiedFiles = 0
    foreach ($file in $files) {
        $blockMapName = $file.GetAttribute('Name')
        $name = $blockMapName.Replace('\', '/')
        if ([string]::IsNullOrWhiteSpace($name) -or $mapped.ContainsKey($name)) {
            throw "Empty or duplicate block-map file name in $label`: $blockMapName"
        }
        $mapped[$name] = $true

        if (-not $entryByName.ContainsKey($name)) { throw "Block map references a missing entry in $label`: $blockMapName" }
        $entry = $entryByName[$name]
        $fileSize = [int64]::Parse($file.GetAttribute('Size'), [Globalization.CultureInfo]::InvariantCulture)
        if ($entry.Length -ne $fileSize) {
            throw "Uncompressed length mismatch in $label`: $blockMapName map=$fileSize zip=$($entry.Length)"
        }

        $header = Read-LocalHeader $archiveStream $entry
        $mapHeaderSize = [int]::Parse($file.GetAttribute('LfhSize'), [Globalization.CultureInfo]::InvariantCulture)
        if ($header.Size -ne $mapHeaderSize) {
            throw "LfhSize mismatch in $label`: $blockMapName map=$mapHeaderSize actual=$($header.Size)"
        }
        if ($header.Name -match '^[\x00-\x7f]+$' -and $header.Name -ne $name) {
            throw "Local-header name mismatch in $label`: map=$name local=$($header.Name)"
        }

        $blocks = @($file.SelectNodes('bm:Block', $ns))
        $expectedBlockCount = if ($fileSize -eq 0) { 0 } else { [int][Math]::Ceiling($fileSize / 65536.0) }
        if ($blocks.Count -ne $expectedBlockCount) {
            throw "Block count mismatch in $label`: $blockMapName expected=$expectedBlockCount actual=$($blocks.Count)"
        }

        $hasCompressedSizes = @($blocks | Where-Object { $_.HasAttribute('Size') }).Count
        if ($blocks.Count -gt 0 -and $hasCompressedSizes -eq $blocks.Count) {
            $compressedBlockSize = [int64]0
            foreach ($block in $blocks) {
                $size = [int64]::Parse($block.GetAttribute('Size'), [Globalization.CultureInfo]::InvariantCulture)
                if ($size -le 0) { throw "Invalid compressed block size in $label`: $blockMapName" }
                $compressedBlockSize += $size
            }

            # MakeAppx writes a two-byte DEFLATE end marker after the block payloads.
            # It is present in the ZIP CompressedLength but is not attributed to a block.
            if ($entry.CompressedLength -ne $compressedBlockSize + 2) {
                throw "Compressed block-size discrepancy in $label`: $blockMapName zip=$($entry.CompressedLength), block payload sum=$compressedBlockSize, expected trailing DEFLATE marker=2."
            }
        }
        elseif ($hasCompressedSizes -ne 0) {
            throw "Mixed compressed/uncompressed block-size metadata in $label`: $blockMapName"
        }
        elseif ($entry.CompressedLength -ne $fileSize) {
            throw "Uncompressed block metadata disagrees with ZIP storage in $label`: $blockMapName"
        }

        $stream = $entry.Open()
        $sha = [Security.Cryptography.SHA256]::Create()
        try {
            $remaining = $fileSize
            foreach ($block in $blocks) {
                $blockLength = [int][Math]::Min(65536, $remaining)
                $buffer = New-Object byte[] $blockLength
                $read = 0
                while ($read -lt $blockLength) {
                    $count = $stream.Read($buffer, $read, $blockLength - $read)
                    if ($count -le 0) { throw "Truncated block data in $label`: $blockMapName" }
                    $read += $count
                }

                $actualHash = [Convert]::ToBase64String($sha.ComputeHash($buffer, 0, $blockLength))
                if ($actualHash -ne $block.GetAttribute('Hash')) {
                    throw "SHA256 mismatch in $label`: $blockMapName block=$($verifiedBlocks + 1)"
                }

                $remaining -= $blockLength
                $verifiedBlocks++
            }

            if ($remaining -ne 0 -or $stream.ReadByte() -ne -1) {
                throw "Uncompressed block boundaries do not cover $label`: $blockMapName"
            }
        }
        finally {
            $sha.Dispose()
            $stream.Dispose()
        }

        $verifiedFiles++
    }

    if ($RequireAllPayloadFiles) {
        $excluded = @('AppxBlockMap.xml', 'AppxSignature.p7x', '[Content_Types].xml', 'AppxMetadata/CodeIntegrity.cat')
        foreach ($name in $entryByName.Keys) {
            if ($mapped.ContainsKey($name) -or $excluded -contains $name) { continue }
            throw "Unmapped APPX payload file in $label`: $name"
        }
    }

    return [pscustomobject]@{
        Label = $label
        Files = $verifiedFiles
        Blocks = $verifiedBlocks
    }
}

$bundleStream = [IO.File]::OpenRead($BundlePath)
$bundleArchive = $null
$bundleResults = [System.Collections.Generic.List[object]]::new()
$innerArchives = [System.Collections.Generic.List[object]]::new()
try {
    $bundleArchive = [System.IO.Compression.ZipArchive]::new($bundleStream, [System.IO.Compression.ZipArchiveMode]::Read, $true)
    $bundleResults.Add((Validate-BlockMap $bundleArchive $bundleStream 'bundle' -RequireBundleManifestOnly))

    $payloads = @($bundleArchive.Entries | Where-Object { $_.FullName.EndsWith('.appx', [StringComparison]::OrdinalIgnoreCase) })
    if ($payloads.Count -eq 0) { throw 'Bundle contains no embedded APPX payloads.' }
    $corePayloads = @($payloads | Where-Object { $_.FullName -match ("_" + [regex]::Escape($Architecture) + '(?:_Debug)?\.appx$') })
    if ($corePayloads.Count -ne 1) { throw "Expected exactly one $Architecture core payload, found $($corePayloads.Count)." }

    foreach ($payload in $payloads) {
        if ($CoreOnly -and $payload -ne $corePayloads[0]) { continue }
        $memory = [IO.MemoryStream]::new()
        $payloadStream = $payload.Open()
        try { $payloadStream.CopyTo($memory) }
        finally { $payloadStream.Dispose() }
        $memory.Position = 0
        $innerArchive = [System.IO.Compression.ZipArchive]::new($memory, [System.IO.Compression.ZipArchiveMode]::Read, $true)
        $innerArchives.Add([pscustomobject]@{ Archive = $innerArchive; Stream = $memory })
        $isCore = $payload -eq $corePayloads[0]
        $label = if ($isCore) { "$Architecture inner app" } else { "resource payload $($payload.Name)" }
        $bundleResults.Add((Validate-BlockMap $innerArchive $memory $label -RequireAllPayloadFiles))
    }
}
finally {
    foreach ($inner in $innerArchives) {
        $inner.Archive.Dispose()
        $inner.Stream.Dispose()
    }
    if ($bundleArchive -ne $null) { $bundleArchive.Dispose() }
    $bundleStream.Dispose()
}

$allFiles = ($bundleResults | Measure-Object -Property Files -Sum).Sum
$allBlocks = ($bundleResults | Measure-Object -Property Blocks -Sum).Sum
$innerCount = $bundleResults.Count - 1
"PASS: decompressed SHA256 block maps, 64-KiB block boundaries, local-header sizes, and compressed-size metadata verified for the outer bundle and $innerCount embedded APPX package(s): $allFiles file records / $allBlocks blocks."
"Bundle: $BundlePath"
