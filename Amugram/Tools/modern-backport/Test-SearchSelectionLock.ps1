#requires -Version 7.2
$ErrorActionPreference = 'Stop'
$source = Get-Content (Join-Path $PSScriptRoot '../../Amugram/ViewModels/Chats/ChatSearchViewModel.cs') -Raw
$body = [regex]::Match($source, '(?s)private async void PreviousExecute\(\).*?private bool PreviousCanExecute\(').Value
if (!$body) { throw 'Previous command missing' }
$lock = $body.IndexOf('using (await _loadMoreLock.WaitAsync())')
$selection = $body.IndexOf('target = items[SelectedIndex + 1];')
$navigation = $body.IndexOf('await Dialog.LoadMessageSliceAsync(null, target.Id);')
if ($lock -lt 0 -or $selection -le $lock -or $navigation -le $selection -or
    $body.Substring($lock, $selection - $lock).Contains('SelectedItem =') -or
    !$body.Contains('SelectedItem == target')) { throw 'Search selection lifecycle contract failed' }
'PASS: search selection is serialized and stale navigation is guarded.'
