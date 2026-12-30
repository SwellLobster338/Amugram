#requires -Version 7.2
$ErrorActionPreference = 'Stop'
$path = Join-Path $PSScriptRoot '../../Amugram/ViewModels/SettingsViewModel.cs'
$source = Get-Content -LiteralPath $path -Raw
$start = $source.IndexOf('private async void AskExecute()')
$end = $source.IndexOf('public void Search(', $start)
if ($start -lt 0 -or $end -lt 0) { throw 'Support handler missing' }
$handler = $source.Substring($start, $end - $start)
foreach ($required in @(
    'var generation = _accountRefreshGeneration;',
    'ContentDialogResult.Primary && generation == _accountRefreshGeneration',
    'generation == _accountRefreshGeneration && response is User user',
    'generation == _accountRefreshGeneration && response is Chat chat'
)) {
    if (!$handler.Contains($required)) { throw "Missing lifecycle guard: $required" }
}
if ($source -notmatch '_accountRefreshGeneration\+\+') { throw 'Navigation invalidation missing' }
'PASS: support navigation ignores stale settings requests.'
