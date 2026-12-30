$ErrorActionPreference = 'Stop'
$appPath = Join-Path $PSScriptRoot '../../Amugram/App.xaml.cs'
$resolved = (Resolve-Path $appPath).Path
$app = [IO.File]::ReadAllText($resolved)
$changed = 'if (++samples >= 60) timer.Stop();'
$original = 'if (++samples >= 300) timer.Stop();'
if ([regex]::Matches($app, [regex]::Escape($changed)).Count -ne 1 -or $app.Contains($original)) {
    throw 'Rollback stopped: App.xaml.cs no longer matches the expected startup timer change.'
}
$app = $app.Replace("                    // The background startup monitor stops after 60 samples;`r`n                    // UI pulses beyond that point cannot affect its trace.`r`n", '')
$app = $app.Replace($changed, $original)
[IO.File]::WriteAllText($resolved, $app)
Write-Output 'Rolled back App startup UI pulse timer lifetime change.'
