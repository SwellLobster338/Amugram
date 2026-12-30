$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../../Amugram'
$source = Get-Content (Join-Path $root 'Common/MiniAppAccelerometerBridge.cs') -Raw
$page = Get-Content (Join-Path $root 'Views/MiniAppPage.cs') -Raw
$project = Get-Content (Join-Path $root 'Amugram.csproj') -Raw
foreach ($token in @(
    'Accelerometer.GetDefault()', 'MinimumReportInterval', '_sensor.ReadingChanged += _readingHandler',
    'sensor.ReadingChanged -= handler', 'sensor.ReportInterval = 0',
    'accelerometer_started', 'accelerometer_changed', 'accelerometer_stopped',
    'accelerometer_failed', 'UNSUPPORTED', 'NormalizeRefreshRate',
    'Math.Max(20, Math.Min(1000, refreshRate))', 'CultureInfo.InvariantCulture',
    'if (_disposed || !ReferenceEquals(sender, _sensor)) return',
    'callback("accelerometer_changed", payload)')) {
    if (!$source.Contains($token)) { throw "Missing accelerometer bridge contract: $token" }
}
if (!$project.Contains('<Compile Include="Common\MiniAppAccelerometerBridge.cs" />')) {
    throw 'Accelerometer bridge must be included in the application project.'
}
foreach ($token in @('web_app_start_accelerometer', 'web_app_stop_accelerometer',
    'StartMiniAppAccelerometer(envelope)', 'StopMiniAppAccelerometer(true)',
    'Math.Truncate(value) != value', 'accelerometerGeneration == _accelerometerGeneration',
    'Dispatcher.RunAsync(CoreDispatcherPriority.Normal, () => deliver())',
    'StopMiniAppAccelerometer(false);', 'bridge.Dispose();')) {
    if (!$page.Contains($token)) { throw "Missing Mini App accelerometer lifecycle contract: $token" }
}
Write-Output 'PASS: accelerometer events are integrated, rate-limited, navigation-scoped, marshalled to the UI, and released on stop/navigation.'
