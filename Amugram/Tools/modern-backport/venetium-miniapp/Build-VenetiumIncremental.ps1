[CmdletBinding()]
param(
    [string]$SourceRoot = 'Q:\src',
    [string]$NinjaPath = 'Q:\tools\ninja\ninja.exe',
    [string]$OutputName = 'w10m-miniapp',
    [ValidateRange(1, 128)][int]$Jobs = 12,
    [switch]$DryRun
)
$ErrorActionPreference = 'Stop'
if ($OutputName -notmatch '^[A-Za-z0-9_-]+$') { throw 'OutputName must be a single directory name.' }
$output = Join-Path (Join-Path $SourceRoot 'out') $OutputName
if (-not (Test-Path -LiteralPath (Join-Path $output 'build.ninja') -PathType Leaf)) { throw "Missing Ninja graph: $output" }
if (-not (Test-Path -LiteralPath $NinjaPath -PathType Leaf)) { throw "Missing Ninja executable: $NinjaPath" }
$environmentNames = @('PYTHONUTF8','DEPOT_TOOLS_WIN_TOOLCHAIN','GYP_MSVS_OVERRIDE_PATH','VW_ATLMFC_DIR','PATH')
$previousEnvironment = @{}
foreach ($name in $environmentNames) {
    $previousEnvironment[$name] = [Environment]::GetEnvironmentVariable($name, 'Process')
}
try {
    [Environment]::SetEnvironmentVariable('PYTHONUTF8', '1', 'Process')
    # GN regeneration needs the locally installed Visual Studio toolchain.
    if (!$env:DEPOT_TOOLS_WIN_TOOLCHAIN) { $env:DEPOT_TOOLS_WIN_TOOLCHAIN = '0' }
    if (!$env:GYP_MSVS_OVERRIDE_PATH) { $env:GYP_MSVS_OVERRIDE_PATH = 'E:/amugram/VS2022Community' }
    if (!$env:VW_ATLMFC_DIR) { $env:VW_ATLMFC_DIR = 'Q:/tools/atlmfc-14.44.35207' }
    $env:PATH = 'Q:/tools/sdk/Bin/10.0.26100.0/x64;Q:/tools/sdk/Bin/10.0.26100.0/x86;Q:/tools/git/cmd;' + $env:PATH
    if ($DryRun) {
        & $NinjaPath -C $output -n -d explain venetium_miniapp_engine
    } else {
        & $NinjaPath -C $output "-j$Jobs" venetium_miniapp_engine
    }
    if ($LASTEXITCODE -ne 0) { throw "Ninja exited with code $LASTEXITCODE" }
} finally {
    foreach ($name in $environmentNames) {
        [Environment]::SetEnvironmentVariable($name, $previousEnvironment[$name], 'Process')
    }
}