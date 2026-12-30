$ErrorActionPreference = 'Stop'
$source = Get-Content -Raw (Join-Path $PSScriptRoot '../../Amugram/Views/Settings/SettingsPasscodePage.xaml.cs')
foreach ($fragment in @('if (_initializing || _toggling || IsEnabled.IsOn == ViewModel.IsEnabled) return;',
    '_initializing = false;', '_toggling = true;', 'finally', '_toggling = false;')) {
    if (!$source.Contains($fragment)) { throw "Missing passcode toggle safeguard $fragment" }
}
Write-Output 'Passcode toggle checks passed'
