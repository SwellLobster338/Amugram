#requires -Version 7.2
[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidateSet('ARM','x64')][string]$Architecture,
    [Parameter(Mandatory)][string]$MSBuildPath,
    [string]$RepositoryRoot = (Resolve-Path (Join-Path $PSScriptRoot '../../..')).Path,
    [Parameter(Mandatory)][string]$LogPath,
    [string]$VenetiumRuntimeDir
)
$ErrorActionPreference = 'Stop'
if (-not (Test-Path -LiteralPath $MSBuildPath -PathType Leaf)) { throw 'MSBuild not found.' }
$root = (Resolve-Path -LiteralPath $RepositoryRoot).Path
if ($Architecture -eq 'ARM') {
    $options = @{ RepositoryRoot=$root; MSBuildPath=$MSBuildPath; LogPath=$LogPath }
    if ($VenetiumRuntimeDir) { $options.VenetiumRuntimeDir=$VenetiumRuntimeDir }
    & (Join-Path $PSScriptRoot 'Build-AmugramArmRelease.ps1') @options
    return
}
# The x64 native dependencies and compatibility adapter must be prepared separately.
# Require explicit opt-in to a prepared environment.
if ($VenetiumRuntimeDir) {
    throw 'The available Venetium runtime is ARM32 only. An x64 runtime and host are required.'
}
if ($env:AMUGRAM_X64_NATIVE_READY -ne '1') {
    throw 'Prepare and verify x64 native dependencies and compatibility inputs, then set AMUGRAM_X64_NATIVE_READY=1.'
}
$project = Join-Path $root 'Amugram/Amugram/Amugram.csproj'
if (-not (Test-Path -LiteralPath $project -PathType Leaf)) { throw 'Project not found.' }
$argsList = @($project, '/t:Build', '/p:Configuration=Release', '/p:Platform=x64',
    '/p:AppxBundlePlatforms=x64', '/p:GenerateAppxPackageOnBuild=true', '/m', "/flp:logfile=$LogPath;verbosity=normal")
& $MSBuildPath @argsList
if ($LASTEXITCODE -ne 0) { throw "x64 MSBuild failed ($LASTEXITCODE). See $LogPath" }
