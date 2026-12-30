#requires -Version 7.2
param([string]$AssetsFile = (Join-Path $PSScriptRoot '../../Amugram/objAmugram/project.assets.json'))
$ErrorActionPreference = 'Stop'
$assets = Get-Content -LiteralPath $AssetsFile -Raw | ConvertFrom-Json
if ($assets.libraries.PSObject.Properties.Name -notcontains 'FFmpegInteropX.FFmpegUWP/4.4.100') { throw 'Restore pinned FFmpeg first.' }
$package = $null
foreach ($folder in $assets.packageFolders.PSObject.Properties.Name) {
    $candidate = Join-Path $folder 'ffmpeginteropx.ffmpeguwp/4.4.100'
    if (Test-Path -LiteralPath $candidate -PathType Container) { $package = $candidate; break }
}
if (!$package) { throw 'Restored FFmpeg package missing.' }
foreach ($name in @('avcodec-58.dll','avdevice-58.dll','avfilter-7.dll','avformat-58.dll','avutil-56.dll','swresample-3.dll','swscale-5.dll')) {
    $path = Join-Path $package "runtimes/win10-x64/native/$name"
    $stream = [IO.File]::OpenRead($path)
    $reader = [IO.BinaryReader]::new($stream)
    try {
        if ($reader.ReadUInt16() -ne 0x5a4d) { throw "Invalid PE: $name" }
        $stream.Position = 0x3c
        $offset = $reader.ReadInt32()
        if ($offset -lt 64 -or $offset -gt $stream.Length - 6) { throw "Invalid PE offset: $name" }
        $stream.Position = $offset
        if ($reader.ReadUInt32() -ne 0x4550 -or $reader.ReadUInt16() -ne 0x8664) { throw "Expected x64 PE: $name" }
    } finally { $reader.Dispose() }
}
Write-Output 'Pinned FFmpeg x64 runtime assets validated.'
