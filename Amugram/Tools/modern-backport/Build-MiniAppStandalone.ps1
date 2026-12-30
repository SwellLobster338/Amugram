#requires -Version 7.2
[CmdletBinding()]
param(
    [string]$RepositoryRoot = 'E:/amugram/Projects/UnigramMobile',
    [string]$RunDirectory = 'E:/amugram/Logs/miniapp-standalone-build',
    [string]$SourceRoot = 'Q:/src',
    [string]$RuntimeDirectory = 'E:/amugram/venetium-runtime-247',
    [switch]$LocalJitProbe
)
$ErrorActionPreference = 'Stop'
New-Item -ItemType Directory -Force -Path $RunDirectory | Out-Null
$statusPath = Join-Path $RunDirectory 'status.json'
function Write-BuildStatus([string]$State, [string]$Stage, [string]$Detail) {
    $record = [ordered]@{ state=$State; stage=$Stage; detail=$Detail; utc=[DateTime]::UtcNow.ToString('o') }
    $record | ConvertTo-Json | Set-Content -LiteralPath $statusPath -Encoding utf8
}
$stage = 'initialize'
try {
    Write-BuildStatus 'running' $stage ''
    $tools = Join-Path $RepositoryRoot 'Amugram/Tools/modern-backport'
    $engine = Join-Path $tools 'venetium-miniapp'
    $stage = 'apply-overlay'
    Write-BuildStatus 'running' $stage ''
    $backup = Join-Path $RunDirectory ('overlay-backup-' + [Guid]::NewGuid().ToString('N'))
    & (Join-Path $engine 'Apply-MiniAppEngineOverlay.ps1') -SourceRoot $SourceRoot -Apply -BackupDirectory $backup -Confirm:$false *> (Join-Path $RunDirectory 'overlay.log')
    $stage = 'incremental-engine'
    Write-BuildStatus 'running' $stage ''
    & (Join-Path $engine 'Build-VenetiumIncremental.ps1') -SourceRoot $SourceRoot -Jobs 8 *> (Join-Path $RunDirectory 'engine.log')
    $stage = 'stage-runtime'
    Write-BuildStatus 'running' $stage ''
    & (Join-Path $engine 'Stage-MiniAppEngineRuntime.ps1') -BuildDirectory (Join-Path $SourceRoot 'out/w10m-miniapp') -OutputDirectory $RuntimeDirectory -Confirm:$false *> (Join-Path $RunDirectory 'stage.log')
    $stage = 'arm-app'
    Write-BuildStatus 'running' $stage ''
    $appOptions = @{ RepositoryRoot=$RepositoryRoot; VenetiumRuntimeDir=$RuntimeDirectory; LocalLegacyIdentity=$true; LocalJitProbe=[bool]$LocalJitProbe; LogPath=(Join-Path $RunDirectory 'app-build.log') }
    & (Join-Path $tools 'Build-AmugramArmRelease.ps1') @appOptions *> (Join-Path $RunDirectory 'app-console.log')
    if ($LASTEXITCODE -ne 0) { throw "App build exit code $LASTEXITCODE" }
    Write-BuildStatus 'complete' 'arm-app' 'Build finished. Verify package before deployment.'
} catch {
    Write-BuildStatus 'failed' $stage $_.Exception.Message
    $_ | Out-String | Add-Content -LiteralPath (Join-Path $RunDirectory 'failure.log')
    exit 1
}
