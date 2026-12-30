$ErrorActionPreference = 'Stop'
$source = Get-Content -Raw (Join-Path $PSScriptRoot '../../Amugram/ViewModels/Folders/FoldersViewModel.cs')
$start = $source.IndexOf('private async void RecommendExecute(')
$end = $source.IndexOf('public RelayCommand<ChatFolderInfo> EditCommand', $start)
if ($start -lt 0 -or $end -lt 0) { throw 'Recommendation handler missing' }
$handler = $source.Substring($start, $end - $start)
foreach ($fragment in @('await ProtoService.SendAsync(new CreateChatFolder', 'result is ChatFolderInfo',
    'Recommended.Remove(filter)', 'result is Error error', 'finally', '_creatingFolders.Remove(filter)')) {
    if (!$handler.Contains($fragment)) { throw "Missing folder creation safeguard $fragment" }
}
Write-Output 'Folder recommendation retry checks passed'
