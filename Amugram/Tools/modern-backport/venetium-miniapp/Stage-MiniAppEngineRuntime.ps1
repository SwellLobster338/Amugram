[CmdletBinding(SupportsShouldProcess=$true)]
param(
    [Parameter(Mandatory=$true)][string]$BuildDirectory,
    [Parameter(Mandatory=$true)][string]$OutputDirectory
)
$ErrorActionPreference = 'Stop'
$source = (Resolve-Path -LiteralPath $BuildDirectory).Path
$output = [IO.Path]::GetFullPath($OutputDirectory)
if (Test-Path -LiteralPath $output) { throw 'Output directory must be new.' }
$required = @('venetium_engine.dll','venetium_engine.pak','icudtl.dat','snapshot_blob.bin','libEGL.dll','libGLESv2.dll')
foreach ($name in $required) {
    $file = Join-Path $source $name
    if (!(Test-Path -LiteralPath $file -PathType Leaf) -or (Get-Item -LiteralPath $file).Length -eq 0) {
        throw "Missing or empty runtime file: $name"
    }
    if ($name.EndsWith('.dll')) {
        $stream = [IO.File]::OpenRead($file)
        $reader = [IO.BinaryReader]::new($stream)
        try {
            if ($reader.ReadUInt16() -ne 0x5a4d) { throw "Invalid PE: $name" }
            $stream.Position = 0x3c
            $offset = $reader.ReadUInt32()
            $stream.Position = $offset
            if ($reader.ReadUInt32() -ne 0x4550) { throw "Invalid PE signature: $name" }
            $machine = $reader.ReadUInt16()
            if ($machine -notin @(0x1c0,0x1c4)) { throw "Expected ARM32 DLL: $name" }
        } finally { $reader.Dispose(); $stream.Dispose() }
    }
}
if ($PSCmdlet.ShouldProcess($output, 'Stage verified ARM32 runtime')) {
    New-Item -ItemType Directory -Path $output | Out-Null
    $manifest = [ordered]@{}
    foreach ($name in $required) {
        $target = Join-Path $output $name
        Copy-Item -LiteralPath (Join-Path $source $name) -Destination $target
        $manifest[$name] = (Get-FileHash -LiteralPath $target -Algorithm SHA256).Hash
    }
    # Keep the verification manifest outside the package payload.
    $manifest | ConvertTo-Json | Set-Content -LiteralPath ($output + '.sha256.json') -Encoding UTF8
}