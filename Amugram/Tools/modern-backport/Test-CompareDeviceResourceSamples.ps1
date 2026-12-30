#requires -Version 7.2
$ErrorActionPreference = 'Stop'
$dir = Join-Path ([IO.Path]::GetTempPath()) ([Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $dir | Out-Null
$before = Join-Path $dir 'before.csv'
$after = Join-Path $dir 'after.csv'
try {
    $rows = foreach ($i in 0..2) {
        [pscustomobject]@{
            TimestampUtc=([DateTimeOffset]::Parse('2026-01-01T00:00:00Z').AddSeconds($i)).ToString('o')
            PackageFullName='Example.App_1.0.0.0_arm__abc'; ProcessId=123; IsRunning=$true
            CPUPercent=10; WorkingSetMiB=100; PrivateWorkingSetMiB=80; CommitMiB=''
            PageFileMiB=''; VirtualSizeMiB=''
        }
    }
    $rows | Export-Csv -LiteralPath $before -NoTypeInformation
    foreach ($row in $rows) { $row.PackageFullName='Example.App_1.0.0.1_arm__abc'; $row.CPUPercent=5 }
    $rows | Export-Csv -LiteralPath $after -NoTypeInformation
    $args = @{ Before=$before; After=$after; BeforeDevice='Lumia'; AfterDevice='Lumia'
        BeforeScenario='scroll'; AfterScenario='scroll'; BeforePower='AC'; AfterPower='AC' }
    $script = Join-Path $PSScriptRoot 'Compare-DeviceResourceSamples.ps1'
    $result = @(& $script @args -WarningAction SilentlyContinue)
    if ($result.Count -ne 3 -or ($result | Where-Object Metric -eq CPUPercent).MeanChangePercent -ne -50) { throw 'Incorrect statistics.' }
    $args.AfterPower='battery'
    $rejected=$false
    try { & $script @args | Out-Null } catch { $rejected=$true }
    if (!$rejected) { throw 'Accepted different power labels.' }
    $args.BeforePower='unknown'; $args.AfterPower='unknown'
    $rejected=$false
    try { & $script @args | Out-Null } catch { $rejected=$true }
    if (!$rejected) { throw 'Accepted unconfirmed power labels.' }
    $args.BeforePower='AC'
    $args.AfterPower='AC'
    foreach ($row in $rows) { $row.PackageFullName='Example.App_1.0.0.1_arm__other' }
    $rows | Export-Csv -LiteralPath $after -NoTypeInformation
    $rejected=$false
    try { & $script @args | Out-Null } catch { $rejected=$true }
    if (!$rejected) { throw 'Accepted different publishers.' }
    foreach ($row in $rows) { $row.PackageFullName='Example.App_1.0.0.1_arm__abc' }
    $rows[1].ProcessId=456
    $rows | Export-Csv -LiteralPath $after -NoTypeInformation
    $rejected=$false
    try { & $script @args | Out-Null } catch { $rejected=$true }
    if (!$rejected) { throw 'Accepted mixed process IDs.' }
    'PASS: Lumia resource comparison statistics and validation.'
} finally {
    foreach ($file in @($before,$after)) { if (Test-Path -LiteralPath $file) { Remove-Item -LiteralPath $file } }
    Remove-Item -LiteralPath $dir
}
