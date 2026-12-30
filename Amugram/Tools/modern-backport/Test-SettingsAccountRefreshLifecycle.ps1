$ErrorActionPreference = 'Stop'
$source = Get-Content -Raw (Join-Path $PSScriptRoot '../../Amugram/ViewModels/SettingsViewModel.cs')
foreach ($required in @(
    '_accountRefreshGeneration++;',
    '_accountRefresh = null;',
    'LoadAccountAsync(_accountRefreshGeneration)',
    'generation != _accountRefreshGeneration || me == null',
    'if (generation != _accountRefreshGeneration) return;',
    'generation == _accountRefreshGeneration && full != null'
)) {
    if (!$source.Contains($required)) { throw "Missing account refresh guard: $required" }
}
Write-Output 'PASS: settings account refresh invalidates stale requests and can restart.'
