$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../../Amugram'
$source = Get-Content (Join-Path $root 'Common/MiniAppGyroscopeBridge.cs') -Raw
$page = Get-Content (Join-Path $root 'Views/MiniAppPage.cs') -Raw
$project = Get-Content (Join-Path $root 'Amugram.csproj') -Raw

foreach ($token in @(
    'using Windows.Devices.Sensors;',
    'using Windows.Foundation;',
    'Gyrometer.GetDefault()',
    'sensor.MinimumReportInterval',
    'sensor.ReportInterval = sensorInterval;',
    'sensor.ReadingChanged += handler;',
    'sensor.ReadingChanged -= handler;',
    'public void Start(JsonObject eventData, Action<string, string> sendEvent)',
    'public void Stop(Action<string, string> sendEvent)',
    'public void Dispose()',
    'Interlocked.Increment(ref _generation)',
    'generation != _generation',
    '!ReferenceEquals(sender, _sensor)',
    'value < 20',
    'value > 1000',
    'Math.Max(requestedInterval, sensor.MinimumReportInterval)',
    'elapsedTicks < minimumTicks',
    '"gyroscope_started"',
    '"gyroscope_stopped"',
    '"gyroscope_failed"',
    '{\"error\":\"UNSUPPORTED\"}',
    '"gyroscope_changed"',
    'payload["x"]',
    'payload["y"]',
    'payload["z"]',
    'ToRadiansPerSecond(args.Reading.AngularVelocityX)',
    'ToRadiansPerSecond(args.Reading.AngularVelocityY)',
    'ToRadiansPerSecond(args.Reading.AngularVelocityZ)',
    'private static double ToRadiansPerSecond(double degreesPerSecond)',
    'double.IsNaN(degreesPerSecond)',
    'double.IsInfinity(degreesPerSecond)',
    'degreesPerSecond * Math.PI / 180.0',
    'sensor.ReadingChanged -= handler;')) {
    if (!$source.Contains($token)) { throw "Missing gyroscope bridge contract: $token" }
}

if ($source.Contains('CoreDispatcher') -or $source.Contains('DispatcherQueue')) {
    throw 'Gyroscope bridge must remain independent of UI dispatch APIs.'
}
$callbackGuard = $source.IndexOf('generation != _generation')
$callbackEmit = $source.IndexOf('transport("gyroscope_changed"')
if ($callbackGuard -lt 0 -or $callbackEmit -lt 0 -or $callbackGuard -gt $callbackEmit) {
    throw 'Stale sensor callbacks must be rejected before event emission.'
}
$minimumGuard = $source.IndexOf('elapsedTicks < minimumTicks')
if ($minimumGuard -lt 0 -or $minimumGuard -gt $callbackEmit) {
    throw 'Gyroscope emissions must respect the requested minimum interval.'
}
foreach ($token in @('web_app_start_gyroscope', 'web_app_stop_gyroscope',
    'StartMiniAppGyroscope(envelope)', 'StopMiniAppGyroscope(true)',
    'gyroscopeGeneration == _gyroscopeGeneration', 'StopMiniAppGyroscope(false);',
    'bridge.Dispose();', 'Dispatcher.RunAsync(CoreDispatcherPriority.Normal, () => deliver())')) {
    if (!$page.Contains($token)) { throw "Missing gyroscope page integration contract: $token" }
}
if (!$project.Contains('<Compile Include="Common\MiniAppGyroscopeBridge.cs" />')) {
    throw 'Gyroscope bridge must be compiled into the application.'
}
Write-Output 'PASS: UWP gyroscope bridge contracts, bounded rate, stale callback guard, and cleanup.'
