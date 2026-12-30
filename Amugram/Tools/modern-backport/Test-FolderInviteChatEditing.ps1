$ErrorActionPreference = 'Stop'
$model = Get-Content -Raw (Join-Path $PSScriptRoot '../../Amugram/ViewModels/Folders/FolderViewModel.cs')
$view = Get-Content -Raw (Join-Path $PSScriptRoot '../../Amugram/Views/Folders/FolderPage.xaml.cs')
foreach ($fragment in @('UpdateInviteLinkChatsAsync', 'new HashSet<long>(link.ChatIds).SetEquals(selected)',
    'new EditChatFolderInviteLink(id, link.InviteLink, link.Name ?? string.Empty, selected)', 'InviteLinks[index] = updated')) {
    if (!$model.Contains($fragment)) { throw "Missing model safeguard $fragment" }
}
foreach ($fragment in @('link.ChatIds.Except(candidates.Select(chat => chat.Id)).Any()',
    'Strings.Resources.Save, false, () => generation == ViewModel.FolderGeneration, link.ChatIds',
    'new HashSet<long>(selectedChatIds)', 'list.SelectedItems.Add(choice)', 'UpdateInviteLinkChatsAsync(link, selection.ChatIds)')) {
    if (!$view.Contains($fragment)) { throw "Missing picker safeguard $fragment" }
}
Write-Output 'Folder invite chat editing checks passed'
