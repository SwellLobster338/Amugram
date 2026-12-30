$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../../Amugram'
$vm = Get-Content -Raw (Join-Path $root 'ViewModels/Folders/FoldersViewModel.cs')
$view = Get-Content -Raw (Join-Path $root 'Views/Folders/FoldersPage.xaml.cs')
foreach ($fragment in @('target < 0 || target >= ids.Count', 'ids[target] = ids[index]',
    'new ReorderChatFolders(ids.ToArray(), 0)', 'finally', '_reorderingFolders = false')) {
    if (!$vm.Contains($fragment)) { throw "Missing folder reorder safeguard $fragment" }
}
foreach ($fragment in @('MoveFolderAsync(chat, -1)', 'MoveFolderAsync(chat, 1)', 'index > 0', 'index < ViewModel.Items.Count - 1')) {
    if (!$view.Contains($fragment)) { throw "Missing folder reorder action $fragment" }
}
Write-Output 'Folder reorder checks passed'
