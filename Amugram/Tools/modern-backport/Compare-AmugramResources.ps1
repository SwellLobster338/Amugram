#requires -Version 7.2
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Before,
    [Parameter(Mandatory)][string]$After,
    [Parameter(Mandatory)][string]$BeforeScenario,
    [Parameter(Mandatory)][string]$AfterScenario,
    [Parameter(Mandatory)][string]$BeforeDevice,
    [Parameter(Mandatory)][string]$AfterDevice
)
$ErrorActionPreference = 'Stop'
if ([string]::IsNullOrWhiteSpace($BeforeScenario) -or $BeforeScenario -cne $AfterScenario -or
    [string]::IsNullOrWhiteSpace($BeforeDevice) -or $BeforeDevice -cne $AfterDevice) {
    throw 'Compare samples from the same device and scenario. Labels must match.'
}

function Read-Samples([string]$path) {
    $rows = @(Import-Csv -LiteralPath $path)
    if ($rows.Count -lt 2 -or @($rows | Where-Object Status -ne 'Running').Count) {
        throw "At least two running samples and no missing samples are required: $path"
    }
    if (@($rows.Revision | Sort-Object -Unique).Count -ne 1 -or
        @($rows.ProcessId | Sort-Object -Unique).Count -ne 1 -or
        @($rows.Utc | Sort-Object -Unique).Count -ne $rows.Count) {
        throw "Samples must describe one process and revision with unique timestamps: $path"
    }
    return ,$rows
}

$left = Read-Samples $Before
$right = Read-Samples $After
$leftPower = @($left.BatteryAcOnline | Sort-Object -Unique)
$rightPower = @($right.BatteryAcOnline | Sort-Object -Unique)
if (($leftPower -join ',') -cne ($rightPower -join ',')) {
    throw 'Power conditions differ between samples.'
}

foreach ($metric in @('CpuPercent', 'WorkingSetBytes', 'PrivateWorkingSetBytes', 'CommitBytes')) {
    $values = @($left | ForEach-Object { $_.$metric })
    $newValues = @($right | ForEach-Object { $_.$metric })
    if (@($values + $newValues | Where-Object { [string]::IsNullOrWhiteSpace($_) }).Count) {
        Write-Warning "Metric unavailable: $metric"
        continue
    }
    $oldStats = $values | ForEach-Object { [double]::Parse($_, [Globalization.CultureInfo]::InvariantCulture) } | Measure-Object -Average -Maximum
    $newStats = $newValues | ForEach-Object { [double]::Parse($_, [Globalization.CultureInfo]::InvariantCulture) } | Measure-Object -Average -Maximum
    [pscustomobject]@{
        Metric = $metric; BeforeSamples = $left.Count; AfterSamples = $right.Count
        BeforeMean = $oldStats.Average; AfterMean = $newStats.Average
        BeforePeak = $oldStats.Maximum; AfterPeak = $newStats.Maximum
        MeanChangePercent = if ($oldStats.Average -ne 0) { 100 * ($newStats.Average - $oldStats.Average) / $oldStats.Average } else { $null }
    }
}
# Labels are supplied by the operator. CSV samples do not establish equal
# interaction, temperature, frame rate or battery discharge on their own.
