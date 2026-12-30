$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../../Amugram'
$diagnostics = Get-Content -Raw (Join-Path $root 'Common/StartupDiagnostics.cs')
$app = Get-Content -Raw (Join-Path $root 'App.xaml.cs')
foreach ($fragment in @('private static void StopMetricsWindow()', 'Interlocked.Exchange(ref _metricsWindowActive, 0);',
    '_monitor?.Dispose();', '_full = true; StopMetricsWindow();', 'if (_path == null) return;')) {
    if (!$diagnostics.Contains($fragment)) { throw "Missing diagnostics lifetime safeguard $fragment" }
}
if (!$app.Contains('if (++samples >= 60 || !StartupDiagnostics.IsMetricsWindowActive) timer.Stop();')) {
    throw 'UI pulse must stop with the monitor'
}
Write-Output 'Diagnostics monitor lifetime checks passed'