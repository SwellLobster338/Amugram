#requires -Version 7.2
param([Parameter(Mandatory)][string]$ArmBundlePath)
$ErrorActionPreference = 'Stop'
$validator = Join-Path $PSScriptRoot 'Test-AppxBlockMapIntegrity.ps1'
& $validator -BundlePath $ArmBundlePath -Architecture ARM -CoreOnly
$rejected = $false
try {
    & $validator -BundlePath $ArmBundlePath -Architecture x64 -CoreOnly
} catch {
    if ($_.Exception.Message -notmatch 'Expected exactly one x64 core payload, found 0') { throw }
    $rejected = $true
}
if (!$rejected) { throw 'ARM bundle was incorrectly accepted as x64.' }
Write-Output 'PASS: ARM bundle accepted for ARM and rejected for x64.'
