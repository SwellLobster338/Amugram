#requires -Version 7.2
[CmdletBinding()]
param(
    [string]$Portal = 'http://127.0.0.1:10080',
    [ValidateRange(1, 120)][int]$Samples = 24,
    [ValidateRange(2, 60)][int]$IntervalSeconds = 5,
    [switch]$IncludeBattery,
    [Parameter(Mandatory)][string]$OutputPath
)

$ErrorActionPreference = 'Stop'
$rows = [Collections.Generic.List[object]]::new()
$batterySamples = [Collections.Generic.List[object]]::new()
for ($i = 0; $i -lt $Samples; $i++) {
    $stamp = [DateTime]::UtcNow.ToString('o')
    try {
        $response = Invoke-RestMethod "$($Portal.TrimEnd('/'))/api/resourcemanager/processes" -TimeoutSec 10
        $processes = @($response.Processes | Where-Object { $_.ImageName -eq 'Amugram.exe' -and $_.IsRunning })
        if ($processes.Count -eq 0) {
            $rows.Add([pscustomobject]@{ Utc=$stamp; Status='NotRunning'; Revision=$null; ProcessId=$null; CpuPercent=$null; WorkingSetBytes=$null; PrivateWorkingSetBytes=$null; CommitBytes=$null })
        }
        foreach ($process in $processes) {
            $rows.Add([pscustomobject]@{
                Utc=$stamp; Status='Running'; Revision=$process.Version.Revision; ProcessId=$process.ProcessId
                CpuPercent=$process.CPUUsage; WorkingSetBytes=$process.WorkingSetSize
                PrivateWorkingSetBytes=$process.PrivateWorkingSet; CommitBytes=$process.TotalCommit
            })
        }
    } catch {
        $rows.Add([pscustomobject]@{ Utc=$stamp; Status='PortalUnavailable'; Revision=$null; ProcessId=$null; CpuPercent=$null; WorkingSetBytes=$null; PrivateWorkingSetBytes=$null; CommitBytes=$null })
    }
    if ($IncludeBattery) {
        $battery = $null
        try { $battery = Invoke-RestMethod "$($Portal.TrimEnd('/'))/api/power/battery" -TimeoutSec 10 } catch { }
        $batterySamples.Add([pscustomobject]@{
            Status = if ($null -eq $battery) { 'Unavailable' } elseif ($battery.BatteryPresent -ne 1) { 'Absent' } else { 'Available' }
            AcOnline = $battery.AcOnline; Charging = $battery.Charging
            RemainingCapacity = $battery.RemainingCapacity; MaximumCapacity = $battery.MaximumCapacity
        })
        $b = $batterySamples[$i]
        for ($j = $rows.Count - 1; $j -ge 0 -and $rows[$j].Utc -eq $stamp; $j--) {
            foreach ($property in $b.PSObject.Properties) {
                $rows[$j] | Add-Member -NotePropertyName ("Battery" + $property.Name) -NotePropertyValue $property.Value
            }
        }
    }
    if ($i + 1 -lt $Samples) { Start-Sleep -Seconds $IntervalSeconds }
}
$rows | Export-Csv -LiteralPath $OutputPath -Encoding utf8
$running = @($rows | Where-Object Status -eq 'Running')
if ($running.Count) {
    [pscustomobject]@{
        Samples=$running.Count
        AverageCpuPercent=($running.CpuPercent | Measure-Object -Average).Average
        PeakCpuPercent=($running.CpuPercent | Measure-Object -Maximum).Maximum
        AverageWorkingSetBytes=($running.WorkingSetBytes | Measure-Object -Average).Average
        PeakWorkingSetBytes=($running.WorkingSetBytes | Measure-Object -Maximum).Maximum
        PeakPrivateWorkingSetBytes=($running.PrivateWorkingSetBytes | Measure-Object -Maximum).Maximum
        PeakCommitBytes=($running.CommitBytes | Measure-Object -Maximum).Maximum
        OtherSamples=@($rows | Where-Object Status -ne 'Running').Count
    }
} else { Write-Warning 'No running Amugram process was sampled. Check the CSV status column.' }
if ($IncludeBattery) {
    $valid = @($batterySamples | Where-Object { $_.Status -eq 'Available' -and $_.AcOnline -eq 0 -and $_.Charging -eq 0 -and $_.MaximumCapacity -gt 0 -and $_.RemainingCapacity -ge 0 -and $_.RemainingCapacity -le $_.MaximumCapacity })
    $delta = $null
    $note = 'Discharge unavailable: AC connected, charging, incomplete telemetry, or no measurable decrease.'
    if ($valid.Count -eq $Samples -and $valid.Count -ge 2 -and $valid[0].MaximumCapacity -eq $valid[-1].MaximumCapacity -and $valid[0].RemainingCapacity -gt $valid[-1].RemainingCapacity) {
        $delta = $valid[0].RemainingCapacity - $valid[-1].RemainingCapacity
        $note = 'Device battery capacity decrease in portal units; includes all device activity.'
    }
    [pscustomobject]@{ BatteryDischargeDelta=$delta; BatteryNote=$note }
}
