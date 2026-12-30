$ErrorActionPreference = 'Stop'
$project = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$page = Get-Content -LiteralPath (Join-Path $project 'Amugram\Views\MiniAppPage.cs') -Raw
$start = $page.IndexOf('private void StartMiniAppOrientation(')
$end = $page.IndexOf('private void StartMiniAppAccelerometer(', $start)
if ($start -lt 0 -or $end -lt 0) { throw 'Orientation bridge not found' }
$bridge = $page.Substring($start, $end - $start)
$checks = @(
    @{ Name = 'routes start and stop'; Pattern = 'web_app_start_device_orientation[\s\S]*web_app_stop_device_orientation' },
    @{ Name = 'requests absolute when asked and falls back to relative'; Pattern = 'GetNamedBoolean\("need_absolute"\)[\s\S]*SensorReadingType\.Absolute[\s\S]*if \(sensor == null\) sensor = Inclinometer\.GetDefault\(SensorReadingType\.Relative\)' },
    @{ Name = 'reports actual absolute mode'; Pattern = 'absolute = sensor != null;[\s\S]*payload\["absolute"\] = JsonValue\.CreateBooleanValue\(absolute\)' },
    @{ Name = 'converts all axes to radians'; Pattern = 'payload\["alpha"\] = JsonValue\.CreateNumberValue\(alpha \* Math\.PI / 180\);[\s\S]*payload\["beta"\] = JsonValue\.CreateNumberValue\(beta \* Math\.PI / 180\);[\s\S]*payload\["gamma"\] = JsonValue\.CreateNumberValue\(gamma \* Math\.PI / 180\)' },
    @{ Name = 'defaults and bounds refresh rate'; Pattern = 'uint interval = 1000;[\s\S]*JsonValueType\.Number[\s\S]*Math\.Max\(20, Math\.Min\(1000, rate\)\)' },
    @{ Name = 'throttles and guards stale readings'; Pattern = 'generation != _orientationGeneration[\s\S]*Stopwatch\.GetTimestamp\(\)[\s\S]*lastReading = now' },
    @{ Name = 'unsubscribes and stops sensor'; Pattern = 'sensor\.ReadingChanged -= handler[\s\S]*sensor\.ReportInterval = 0' }
)
foreach ($check in $checks) {
    $source = if ($check.Name -eq 'routes start and stop') { $page } else { $bridge }
    if ($source -notmatch $check.Pattern) { throw "FAIL: $($check.Name)" }
    Write-Output "PASS: $($check.Name)"
}
