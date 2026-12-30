$ErrorActionPreference = 'Stop'
$source = Get-Content -Raw (Join-Path $PSScriptRoot '../../Amugram/ViewModels/Folders/FolderViewModel.cs')
$start = $source.IndexOf('private async void SendExecute()')
$end = $source.IndexOf('public Task<BaseObject> SendAsync()', $start)
if ($start -lt 0 -or $end -lt 0) { throw 'Folder save handler missing' }
$handler = $source.Substring($start, $end - $start)
foreach ($fragment in @('if (_savingFolder || !SendCanExecute()) return;', 'await SendAsync()',
    'response is ChatFolderInfo', 'response is Error error', 'finally', '_savingFolder = false')) {
    if (!$handler.Contains($fragment)) { throw "Missing folder save safeguard $fragment" }
}
Write-Output 'Folder save lifetime checks passed'
