$ErrorActionPreference = 'Stop'
$view = Get-Content -Raw (Join-Path $PSScriptRoot '../../Amugram/Views/Folders/FolderPage.xaml.cs')
$helper = Get-Content -Raw (Join-Path $PSScriptRoot '../../Amugram/Common/MessageHelper.cs')
foreach ($fragment in @('Strings.Resources.ShareLink', 'MessageHelper.NavigateToShare(link.InviteLink, true)',
    'Strings.Resources.CopyLink', 'data.SetText(link.InviteLink)')) {
    if (!$view.Contains($fragment)) { throw "Missing folder sharing action $fragment" }
}
if (!$helper.Contains('SharePopup.GetForCurrentView().ShowAsync(text, hasUrl)')) { throw 'Share dialog integration missing' }
Write-Output 'Folder invite sharing checks passed'
