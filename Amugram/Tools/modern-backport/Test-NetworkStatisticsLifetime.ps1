$ErrorActionPreference = 'Stop'
$source = Get-Content -Raw (Join-Path $PSScriptRoot '../../Amugram/ViewModels/Settings/SettingsNetworkViewModel.cs')
foreach ($fragment in @('var version = ++_loadVersion;', 'if (version != _loadVersion) return;',
    '++_loadVersion;', 'if (_resetting) return;', 'if (result is Error error)',
    'await MessagePopup.ShowAsync(error.Message, Strings.Resources.AppName, Strings.Resources.OK);', '_resetting = false;')) {
    if (!$source.Contains($fragment)) { throw "Missing network statistics safeguard $fragment" }
}
Write-Output 'Network statistics lifetime checks passed'
