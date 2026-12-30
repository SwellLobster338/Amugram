$ErrorActionPreference = 'Stop'
$global:AmugramTestSampleIndex = 0
function Invoke-RestMethod {
    $global:AmugramTestSampleIndex++
    if ($global:AmugramTestSampleIndex -eq 1 -or $global:AmugramTestSampleIndex -eq 3) {
        return @{ Processes = @(@{ PackageFullName = 'test'; ProcessId = 1; IsRunning = $true
            CPUUsage = 10; WorkingSetSize = 1MB; PrivateWorkingSet = 1MB; TotalCommit = 2MB }) }
    }
    return @{ Processes = @() }
}
function Start-Sleep {}
$rows = @(& (Join-Path $PSScriptRoot 'Get-DeviceResourceSamples.ps1') -PackageFullName test -SampleCount 8 -IntervalSeconds 1 -AllowProcessExit 3>$null)
if ($rows.Count -ne 2 -or $global:AmugramTestSampleIndex -ne 5) { throw 'Partial samples or transient absence handling failed.' }
Write-Output 'PASS: resource samples survive transient absence and process termination.'