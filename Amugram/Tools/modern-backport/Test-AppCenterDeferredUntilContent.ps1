$ErrorActionPreference = 'Stop'

function Get-Method([string]$source, [string]$signature) {
    $start = $source.IndexOf($signature, [StringComparison]::Ordinal)
    if ($start -lt 0) { throw "Missing method: $signature" }
    $open = $source.IndexOf('{', $start)
    $depth = 1
    for ($end = $open + 1; $depth -gt 0 -and $end -lt $source.Length; $end++) {
        if ($source[$end] -eq '{') { $depth++ }
        elseif ($source[$end] -eq '}') { $depth-- }
    }
    if ($depth -ne 0) { throw "Unbalanced method: $signature" }
    $source.Substring($start, $end - $start)
}

$appPath = Join-Path $PSScriptRoot '../../Amugram/App.xaml.cs'
$rootPath = Join-Path $PSScriptRoot '../../Amugram/Views/Host/RootPage.xaml.cs'
$app = [IO.File]::ReadAllText([IO.Path]::GetFullPath($appPath))
$root = [IO.File]::ReadAllText([IO.Path]::GetFullPath($rootPath))

$constructor = Get-Method $app 'public App()'
$notify = Get-Method $app 'internal void NotifyStartupContentReady()'
$schedule = Get-Method $app 'private void ScheduleAppCenterInitialization()'
$initialize = Get-Method $app 'public override async Task OnInitializeAsync(IActivatedEventArgs args)'

if ($constructor.Contains('Microsoft.AppCenter.AppCenter.Start(') -or $constructor.Contains('Analytics.TrackEvent(')) {
    throw 'AppCenter initialization or startup analytics remain in the cold App constructor.'
}
if (!$notify.Contains('ScheduleAppCenterInitialization();')) {
    throw 'The first usable-content callback does not schedule deferred AppCenter initialization.'
}
if (!$root.Contains('StartupDiagnostics.Stage("Root.firstContent.ready");') -or !$root.Contains('NotifyStartupContentReady();')) {
    throw 'Root first-content readiness is not wired to the deferred startup task.'
}
foreach ($required in @(
    'Interlocked.Exchange(ref _appCenterInitializationScheduled, 1)',
    'Task.Run(() =>',
    'Microsoft.AppCenter.AppCenter.Start(',
    'Analytics.TrackEvent($"{major}.{minor}.{build}")',
    'Analytics.TrackEvent(AnalyticsInfo.VersionInfo.DeviceFamily)',
    'AppCenter.initialize.begin',
    'AppCenter.initialize.done')) {
    if (!$schedule.Contains($required)) { throw "Deferred AppCenter initialization lost: $required" }
}
if ($schedule.Contains('SettingsService.Current.UserId') -or $schedule.Contains('AppCenter.SetUserId(')) {
    throw 'Deferred startup must not add Telegram account identifiers to AppCenter telemetry.'
}
if (!$initialize.Contains('if (splash == null) ScheduleAppCenterInitialization();')) {
    throw 'Prelaunch or auxiliary activation no longer initializes AppCenter.'
}
if ($app -notmatch 'if \(System\.Threading\.Volatile\.Read\(ref _appCenterInitialized\) != 0\)[\s\S]{0,80}Microsoft\.AppCenter\.Crashes\.Crashes\.TrackError') {
    throw 'Crash tracking is not guarded until AppCenter startup completes.'
}

Write-Output 'AppCenter is deferred until first content; activation fallback and account telemetry context are preserved.'
