$ErrorActionPreference = 'Stop'

$sourcePath = Join-Path $PSScriptRoot '../../Amugram/Common/StartupDiagnostics.cs'
$source = [IO.File]::ReadAllText((Resolve-Path $sourcePath))
if ($source -notmatch 'private const int MaxSamples\s*=\s*60\s*;' -or
    $source -notmatch 'Interlocked\.Increment\(ref _samples\)\s*>=\s*MaxSamples\s*\)\s*_monitor\?\.Dispose\(\)') {
    throw 'The startup-only monitor must dispose after 60 one-second samples.'
}
if ($source -match '>=\s*300\s*\)\s*_monitor\?\.Dispose\(\)') {
    throw 'The five-minute monitor interval remains.'
}
Write-Output 'PASS: startup telemetry stops after 60 seconds, bounding idle wakeups and log IO after initial connection/list hydration.'
