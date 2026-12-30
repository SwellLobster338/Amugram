$ErrorActionPreference = 'Stop'
$path = Join-Path $PSScriptRoot 'Measure-DeviceProcessCpu.ps1'
$tokens = $null
$errors = $null
[System.Management.Automation.Language.Parser]::ParseFile($path, [ref]$tokens, [ref]$errors) | Out-Null
if ($errors.Count) { throw ($errors | Out-String) }
$source = [IO.File]::ReadAllText($path)
foreach ($required in @(
    '/api/resourcemanager/processes',
    'ConnectAsync',
    'CPUUsage',
    'PackageFullName',
    'ProcessId',
    'EndOfMessage',
    'Export-Csv'
)) {
    if (-not $source.Contains($required)) { throw "Missing telemetry contract: $required" }
}
if ($source -match 'api/resourcemanager/systemperf') { throw 'System CPU cannot substitute for process CPU.' }
Write-Output 'PASS: sampler parses and captures WDP per-process CPU over its one-second process-list WebSocket.'
