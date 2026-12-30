#requires -Version 7.2
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$PackageFullName,
    [Parameter(Mandatory)][string]$OutputPath,
    [string]$Portal = 'http://127.0.0.1:10080',
    [ValidateRange(1,3600)][int]$Seconds = 120,
    [ValidateRange(1,30)][int]$IntervalSeconds = 2,
    [ValidateScript({ $_ -eq 0 -or ($_ -ge 200 -and $_ -le 30000) })][int]$IntervalMilliseconds = 0
)
$ErrorActionPreference = 'Stop'
if ($PackageFullName -notmatch '^SwellLobster338\.Amugram_[A-Za-z0-9._]+$') {
    throw 'Expected an Amugram package full name.'
}
if (Test-Path -LiteralPath $OutputPath) { throw 'OutputPath must be a new file.' }
$clock = [Diagnostics.Stopwatch]::StartNew()
do {
    $utc = [DateTime]::UtcNow.ToString('o')
    try {
        $result = Invoke-RestMethod ($Portal.TrimEnd('/') + '/api/resourcemanager/processes') -TimeoutSec 15
        $process = $result.Processes | Where-Object PackageFullName -eq $PackageFullName | Select-Object -First 1
        $row = [ordered]@{ Utc=$utc; ElapsedMs=$clock.ElapsedMilliseconds; Status=if ($process) {'running'} else {'absent'}
            ProcessId=$process.ProcessId; Cpu=$process.CPUUsage; Commit=$process.TotalCommit
            PageFile=$process.PageFileUsage; WorkingSet=$process.WorkingSetSize; PrivateWorkingSet=$process.PrivateWorkingSet }
    } catch {
        $row = [ordered]@{ Utc=$utc; ElapsedMs=$clock.ElapsedMilliseconds; Status='portal_error'
            ProcessId=$null; Cpu=$null; Commit=$null; PageFile=$null; WorkingSet=$null; PrivateWorkingSet=$null }
    }
    [pscustomobject]$row | Export-Csv -LiteralPath $OutputPath -Append -Encoding utf8
    Start-Sleep -Milliseconds $(if ($IntervalMilliseconds) { $IntervalMilliseconds } else { $IntervalSeconds * 1000 })
} while ($clock.Elapsed.TotalSeconds -lt $Seconds)
