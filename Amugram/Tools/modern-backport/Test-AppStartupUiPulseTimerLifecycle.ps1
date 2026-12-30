$ErrorActionPreference = 'Stop'
$appPath = Join-Path $PSScriptRoot '../../Amugram/App.xaml.cs'
$diagPath = Join-Path $PSScriptRoot '../../Amugram/Common/StartupDiagnostics.cs'
$app = [IO.File]::ReadAllText((Resolve-Path $appPath))
$diag = [IO.File]::ReadAllText((Resolve-Path $diagPath))

if ($app -notmatch 'var timer = new DispatcherTimer \{ Interval = TimeSpan\.FromSeconds\(1\) \};[\s\S]*?StartupDiagnostics\.UiPulse\(\);[\s\S]*?if \(\+\+samples >= 60\) timer\.Stop\(\);') {
    throw 'The startup UI pulse timer must stop after 60 one-second ticks.'
}
if ($app -match '\+\+samples >= 300') {
    throw 'The five-minute DispatcherTimer lifetime remains.'
}
if ($diag -notmatch 'MaxSamples\s*=\s*60\s*;[\s\S]*?Interlocked\.Increment\(ref _samples\)\s*>=\s*MaxSamples') {
    throw 'The background monitor duration no longer matches the UI pulse lifetime assumption.'
}
Write-Output 'PASS: UI pulses stop after the same 60-sample startup window as the heartbeat monitor.'
