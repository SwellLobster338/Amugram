$ErrorActionPreference = 'Stop'
$source = Get-Content -Raw (Join-Path $PSScriptRoot '../../Amugram/ViewModels/Folders/FoldersViewModel.cs')
$start = $source.IndexOf('private async void DeleteExecute(')
$end = $source.IndexOf('public RelayCommand CreateCommand', $start)
if ($start -lt 0 -or $end -lt 0) { throw 'Folder deletion handler missing' }
$handler = $source.Substring($start, $end - $start)
foreach ($fragment in @('_deletingFolders.Add(filter.Id)', 'confirm != ContentDialogResult.Primary',
    'await ProtoService.SendAsync(new DeleteChatFolder', 'result is Error error', 'finally', '_deletingFolders.Remove(filter.Id)')) {
    if (!$handler.Contains($fragment)) { throw "Missing folder deletion safeguard $fragment" }
}
Write-Output 'Folder deletion lifetime checks passed'
