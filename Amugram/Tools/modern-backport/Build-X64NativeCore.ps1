#requires -Version 7.2
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$MSBuildPath,
    [string]$ProjectRoot = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path,
    [ValidateRange(1,32)][int]$Jobs = 4
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath $ProjectRoot).Path
if (!(Test-Path -LiteralPath $MSBuildPath -PathType Leaf)) { throw 'MSBuild missing.' }
$solution = $root.Replace('\','/') + '/'
foreach ($project in @('Amugram.Native/Amugram.Native.vcxproj','Amugram.Native.Media/Amugram.Native.Media.vcxproj')) {
    $path = Join-Path $root $project
    if (!(Test-Path -LiteralPath $path -PathType Leaf)) { throw "Missing project: $path" }
    & $MSBuildPath $path '/t:Build' '/p:Configuration=Release' '/p:Platform=x64' "/p:SolutionDir=$solution" "/m:$Jobs" '/v:minimal'
    if ($LASTEXITCODE -ne 0) { throw "x64 build failed: $project" }
}
foreach ($relative in @('x64/Release/Amugram.Native/Unigram.Native.dll','x64/Release/Amugram.Native.Media/Unigram.Native.Media.dll')) {
    $path = Join-Path $root $relative
    $stream = [IO.File]::OpenRead($path)
    $reader = [IO.BinaryReader]::new($stream)
    try {
        if ($reader.ReadUInt16() -ne 0x5a4d) { throw "Invalid PE: $path" }
        $stream.Position = 0x3c
        $offset = $reader.ReadInt32()
        if ($offset -lt 64 -or $offset -gt $stream.Length - 6) { throw "Invalid PE offset: $path" }
        $stream.Position = $offset
        if ($reader.ReadUInt32() -ne 0x4550 -or $reader.ReadUInt16() -ne 0x8664) { throw "Expected x64 PE: $path" }
    } finally { $reader.Dispose() }
    Write-Output "Validated x64: $path"
}