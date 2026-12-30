#requires -Version 7.2
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Before,
    [Parameter(Mandatory)][string]$After,
    [Parameter(Mandatory)][string]$BeforeDevice,
    [Parameter(Mandatory)][string]$AfterDevice,
    [Parameter(Mandatory)][string]$BeforeScenario,
    [Parameter(Mandatory)][string]$AfterScenario,
    [Parameter(Mandatory)][string]$BeforePower,
    [Parameter(Mandatory)][string]$AfterPower
)
$ErrorActionPreference = 'Stop'
foreach ($pair in @(
    @{ A=$BeforeDevice; B=$AfterDevice },
    @{ A=$BeforeScenario; B=$AfterScenario },
    @{ A=$BeforePower; B=$AfterPower }
)) {
    if ([string]::IsNullOrWhiteSpace($pair.A) -or $pair.A -cne $pair.B) {
        throw 'Device, scenario and power labels must be explicit and identical.'
    }
}
if ($BeforePower -notin @('AC','Battery')) {
    throw 'Power must be confirmed as AC or Battery before comparing captures.'
}
function Read-DeviceSamples([string]$Path) {
    $rows = @(Import-Csv -LiteralPath $Path)
    if ($rows.Count -lt 2) { throw 'At least two samples are required.' }
    foreach ($field in @('TimestampUtc','PackageFullName','ProcessId','IsRunning','CPUPercent','WorkingSetMiB','PrivateWorkingSetMiB')) {
        if ($field -notin $rows[0].PSObject.Properties.Name) { throw "Missing field $field." }
    }
    $package = $rows[0].PackageFullName
    $process = $rows[0].ProcessId
    if ([string]::IsNullOrWhiteSpace($package) -or $process -notmatch '^[1-9][0-9]*$') {
        throw 'Invalid package or process ID.'
    }
    $previous = [DateTimeOffset]::MinValue
    $metrics = @('CPUPercent','WorkingSetMiB','PrivateWorkingSetMiB','CommitMiB','PageFileMiB','VirtualSizeMiB')
    $values = @{}
    foreach ($metric in $metrics) { $values[$metric] = [Collections.Generic.List[double]]::new() }
    foreach ($row in $rows) {
        if ($row.PackageFullName -cne $package -or $row.ProcessId -cne $process -or $row.IsRunning -ine 'True') {
            throw 'Samples must describe one running package process.'
        }
        $time = [DateTimeOffset]::Parse($row.TimestampUtc, [Globalization.CultureInfo]::InvariantCulture)
        if ($time.Offset -ne [TimeSpan]::Zero -or $time -le $previous) { throw 'UTC timestamps must increase.' }
        $previous = $time
        foreach ($metric in $metrics) {
            $raw = $row.$metric
            if ([string]::IsNullOrWhiteSpace($raw)) {
                if ($metric -in @('CPUPercent','WorkingSetMiB','PrivateWorkingSetMiB')) { throw "Missing $metric." }
                continue
            }
            $number = 0.0
            if (![double]::TryParse($raw, [Globalization.NumberStyles]::Float, [Globalization.CultureInfo]::InvariantCulture, [ref]$number) -or
                ![double]::IsFinite($number) -or $number -lt 0) { throw "Invalid $metric." }
            $values[$metric].Add($number)
        }
    }
    [pscustomobject]@{ Count=$rows.Count; Package=$package; Values=$values }
}
$left = Read-DeviceSamples $Before
$right = Read-DeviceSamples $After
# Revisions may differ, but the application identity must remain the same.
$identityPattern = '^(.+?)_[0-9]+\.[0-9]+\.[0-9]+\.[0-9]+_([^_]+)__([^_]+)$'
if ($left.Package -notmatch $identityPattern) { throw 'Invalid before package full name.' }
$identity = $Matches[1], $Matches[2], $Matches[3] -join '|'
if ($right.Package -notmatch $identityPattern -or
    ($Matches[1], $Matches[2], $Matches[3] -join '|') -cne $identity) { throw 'Package identities differ.' }
foreach ($metric in @('CPUPercent','WorkingSetMiB','PrivateWorkingSetMiB','CommitMiB','PageFileMiB','VirtualSizeMiB')) {
    $a = $left.Values[$metric]; $b = $right.Values[$metric]
    if ($a.Count -ne $left.Count -or $b.Count -ne $right.Count) {
        Write-Warning "Incomplete metric omitted: $metric"
        continue
    }
    $old = $a | Measure-Object -Average -Maximum
    $new = $b | Measure-Object -Average -Maximum
    [pscustomobject]@{
        Metric=$metric; BeforeSamples=$left.Count; AfterSamples=$right.Count
        BeforeMean=$old.Average; AfterMean=$new.Average
        BeforePeak=$old.Maximum; AfterPeak=$new.Maximum
        MeanChangePercent=if ($old.Average -ne 0) { 100 * ($new.Average - $old.Average) / $old.Average } else { $null }
    }
}
Write-Verbose 'Labels are operator-supplied. Samples do not measure temperature, FPS or battery discharge; match sampling intervals and interaction manually.'
