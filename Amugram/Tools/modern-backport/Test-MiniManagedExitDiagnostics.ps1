[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../../Amugram'
$app = Get-Content -LiteralPath (Join-Path $root 'App.xaml.cs') -Raw
if ($app -notmatch '(?s)ExitWithMiniDiagnostic\(string reason\).*?#if VENETIUM_MINIAPP\s+MarkMiniLifecycle\(reason\);\s+#endif\s+Windows\.UI\.Xaml\.Application\.Current\.Exit\(\);') {
    throw 'The managed exit wrapper must record before exiting.'
}
$sites = @{
    'App.xaml.cs' = 'exit_app_service'
    'Views/MainPage.xaml.cs' = 'exit_shortcut'
    'ViewModels/MainViewModel.cs' = 'exit_update_main'
    'ViewModels/Settings/SettingsAdvancedViewModel.cs' = 'exit_update_settings'
}
foreach ($site in $sites.GetEnumerator()) {
    $source = Get-Content -LiteralPath (Join-Path $root $site.Key) -Raw
    if (!$source.Contains('ExitWithMiniDiagnostic("' + $site.Value + '")')) {
        throw "Missing managed exit marker: $($site.Key)"
    }
}
Write-Output 'PASS: managed application exit paths record fixed diagnostic reasons.'
