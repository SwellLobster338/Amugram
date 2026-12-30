[CmdletBinding()]
param(
    [string]$DevicePortalBaseUri = 'http://127.0.0.1:10080',
    [Parameter(Mandatory = $true)]
    [string]$PackageFullName,
    [ValidateRange(1, 3600)]
    [int]$SampleCount = 1,
    [ValidateRange(1, 60)]
    [int]$IntervalSeconds = 2,
    [switch]$AllowProcessExit,
    [string]$OutputPath
)

$ErrorActionPreference = 'Stop'
$base = $DevicePortalBaseUri.TrimEnd('/')
$samples = [Collections.Generic.List[object]]::new()
$missingSamples = 0

for ($index = 0; $index -lt $SampleCount; $index++) {
    $snapshot = Invoke-RestMethod -Uri "$base/api/resourcemanager/processes" -TimeoutSec 15
    $process = @($snapshot.Processes | Where-Object { $_.PackageFullName -eq $PackageFullName }) | Select-Object -First 1
    if ($null -eq $process) {
        # A process can be absent from a single portal snapshot while starting.
        # Preserve collected measurements when a reproduced crash ends it.
        if ($AllowProcessExit -and $samples.Count -gt 0) {
            $missingSamples++
            if ($missingSamples -ge 2) {
                Write-Warning 'Package process was absent in two consecutive snapshots; returning partial measurements.'
                break
            }
            if ($index + 1 -lt $SampleCount) { Start-Sleep -Seconds $IntervalSeconds }
            continue
        }
        throw "Package process was not returned by Device Portal: $PackageFullName"
    }
    $missingSamples = 0

    $samples.Add([pscustomobject]@{
        TimestampUtc = [DateTime]::UtcNow.ToString('o')
        PackageFullName = $process.PackageFullName
        ProcessId = $process.ProcessId
        IsRunning = [bool]$process.IsRunning
        CPUPercent = [double]$process.CPUUsage
        WorkingSetMiB = [math]::Round(([double]$process.WorkingSetSize / 1MB), 2)
        PrivateWorkingSetMiB = [math]::Round(([double]$process.PrivateWorkingSet / 1MB), 2)
        CommitMiB = if ($null -ne $process.TotalCommit) { [math]::Round(([double]$process.TotalCommit / 1MB), 2) } else { $null }
        PageFileMiB = if ($null -ne $process.PageFileUsage) { [math]::Round(([double]$process.PageFileUsage / 1MB), 2) } else { $null }
        VirtualSizeMiB = if ($null -ne $process.VirtualSize) { [math]::Round(([double]$process.VirtualSize / 1MB), 2) } else { $null }
    })

    if ($index + 1 -lt $SampleCount) {
        Start-Sleep -Seconds $IntervalSeconds
    }
}

if (-not [string]::IsNullOrWhiteSpace($OutputPath)) {
    $parent = Split-Path -Parent $OutputPath
    if ($parent -and -not (Test-Path -LiteralPath $parent)) {
        New-Item -ItemType Directory -Path $parent -Force | Out-Null
    }
    $invariantSamples = foreach ($sample in $samples) {
        [pscustomobject]@{
            TimestampUtc = $sample.TimestampUtc
            PackageFullName = $sample.PackageFullName
            ProcessId = $sample.ProcessId
            IsRunning = $sample.IsRunning
            CPUPercent = ([double]$sample.CPUPercent).ToString('0.##', [Globalization.CultureInfo]::InvariantCulture)
            WorkingSetMiB = ([double]$sample.WorkingSetMiB).ToString('0.##', [Globalization.CultureInfo]::InvariantCulture)
            PrivateWorkingSetMiB = ([double]$sample.PrivateWorkingSetMiB).ToString('0.##', [Globalization.CultureInfo]::InvariantCulture)
            CommitMiB = if ($null -ne $sample.CommitMiB) { ([double]$sample.CommitMiB).ToString('0.##', [Globalization.CultureInfo]::InvariantCulture) } else { '' }
            PageFileMiB = if ($null -ne $sample.PageFileMiB) { ([double]$sample.PageFileMiB).ToString('0.##', [Globalization.CultureInfo]::InvariantCulture) } else { '' }
            VirtualSizeMiB = if ($null -ne $sample.VirtualSizeMiB) { ([double]$sample.VirtualSizeMiB).ToString('0.##', [Globalization.CultureInfo]::InvariantCulture) } else { '' }
        }
    }
    if ($PSVersionTable.PSVersion.Major -lt 6) {
        $invariantSamples | Export-Csv -LiteralPath $OutputPath -NoTypeInformation -Encoding UTF8
    } else {
        $invariantSamples | Export-Csv -LiteralPath $OutputPath -Encoding UTF8
    }
}

$samples
