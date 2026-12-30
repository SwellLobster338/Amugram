#requires -Version 7.2
$ErrorActionPreference = 'Stop'
$directory = Join-Path ([IO.Path]::GetTempPath()) ([guid]::NewGuid().ToString('N'))
[IO.Directory]::CreateDirectory($directory) | Out-Null
$before = Join-Path $directory 'before.csv'
$after = Join-Path $directory 'after.csv'
try {
    @(
        [pscustomobject]@{ Utc='1'; Status='Running'; Revision=1; ProcessId=10; CpuPercent=20; WorkingSetBytes=100; PrivateWorkingSetBytes=50; CommitBytes=200; BatteryAcOnline=1 }
        [pscustomobject]@{ Utc='2'; Status='Running'; Revision=1; ProcessId=10; CpuPercent=40; WorkingSetBytes=100; PrivateWorkingSetBytes=50; CommitBytes=200; BatteryAcOnline=1 }
    ) | Export-Csv -LiteralPath $before
    @(
        [pscustomobject]@{ Utc='1'; Status='Running'; Revision=2; ProcessId=20; CpuPercent=10; WorkingSetBytes=80; PrivateWorkingSetBytes=40; CommitBytes=160; BatteryAcOnline=1 }
        [pscustomobject]@{ Utc='2'; Status='Running'; Revision=2; ProcessId=20; CpuPercent=20; WorkingSetBytes=80; PrivateWorkingSetBytes=40; CommitBytes=160; BatteryAcOnline=1 }
    ) | Export-Csv -LiteralPath $after
    $script = Join-Path $PSScriptRoot 'Compare-AmugramResources.ps1'
    $result = @(& $script -Before $before -After $after -BeforeScenario Chat -AfterScenario Chat -BeforeDevice Lumia -AfterDevice Lumia)
    if ($result.Count -ne 4 -or $result[0].MeanChangePercent -ne -50 -or $result[1].MeanChangePercent -ne -20) { throw 'Incorrect resource comparison.' }
    $rejected = $false
    try { & $script -Before $before -After $after -BeforeScenario Chat -AfterScenario Media -BeforeDevice Lumia -AfterDevice Lumia | Out-Null }
    catch { $rejected = $true }
    if (!$rejected) { throw 'Mismatched scenarios were accepted.' }
    'Resource comparison contracts passed.'
}
finally {
    if (Test-Path -LiteralPath $before) { Remove-Item -LiteralPath $before }
    if (Test-Path -LiteralPath $after) { Remove-Item -LiteralPath $after }
    [IO.Directory]::Delete($directory)
}
