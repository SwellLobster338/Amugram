#requires -Version 7.2
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$RuntimeDirectory,
    [Parameter(Mandatory)][string]$ManifestPath
)
$ErrorActionPreference = 'Stop'
$directory = (Resolve-Path -LiteralPath $RuntimeDirectory).Path
$manifest = Get-Content -LiteralPath $ManifestPath -Raw | ConvertFrom-Json
$required = @('venetium_engine.dll','venetium_engine.pak','icudtl.dat','snapshot_blob.bin','libEGL.dll','libGLESv2.dll')
$properties = @($manifest.PSObject.Properties)
if ($properties.Count -ne $required.Count -or
    @($properties.Name | Where-Object { $_ -cnotin $required }).Count) {
    throw 'Runtime manifest must contain exactly the required files.'
}
$items = @(Get-ChildItem -LiteralPath $directory -Force)
if ($items.Count -ne $required.Count -or
    @($items | Where-Object { $_.PSIsContainer -or $_.Name -cnotin $required -or
        ($_.Attributes -band [IO.FileAttributes]::ReparsePoint) }).Count) {
    throw 'Runtime directory must contain only the six regular runtime files.'
}
foreach ($name in $required) {
    $file = Join-Path $directory $name
    $expected = $manifest.$name
    if ($expected -notmatch '^[0-9a-fA-F]{64}$' -or
        !(Test-Path -LiteralPath $file -PathType Leaf) -or
        (Get-Item -LiteralPath $file).Length -eq 0 -or
        (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash -ine $expected) {
        throw "Runtime hash mismatch or missing file: $name"
    }
    if ($name.EndsWith('.dll')) {
        $stream = [IO.File]::OpenRead($file)
        $reader = [IO.BinaryReader]::new($stream)
        try {
            if ($reader.ReadUInt16() -ne 0x5a4d) { throw "Invalid PE: $name" }
            $stream.Position = 0x3c
            $stream.Position = $reader.ReadUInt32()
            if ($reader.ReadUInt32() -ne 0x4550 -or $reader.ReadUInt16() -notin @(0x1c0,0x1c4)) {
                throw "Expected ARM32 PE: $name"
            }
        } finally { $reader.Dispose(); $stream.Dispose() }
    }
}
Write-Output 'PASS: six pinned ARM32 Mini App runtime files.'
