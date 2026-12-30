$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../../Amugram'
[xml]$view = Get-Content -Raw (Join-Path $root 'Views/ProfilePage.xaml')
$button = $view.SelectSingleNode('//*[@Click="PersonalChat_Click"]')
if (!$button -or $button.GetAttribute('Visibility') -ne 'Collapsed') { throw 'Personal chat must be hidden until loaded' }
$page = Get-Content -Raw (Join-Path $root 'Views/ProfilePage.xaml.cs')
foreach ($fragment in @('fullInfo.PersonalChatId', 'if (personalChatId == 0) return;', 'version != _personalChatLoadVersion', 'ViewModel.Chat?.Id != profileId', 'PersonalChatPhoto.SetChat', 'ViewModel.OpenPersonalChat')) {
    if (!$page.Contains($fragment)) { throw "Missing personal chat behavior $fragment" }
}
$model = Get-Content -Raw (Join-Path $root 'ViewModels/ProfileViewModel.cs')
if (!$model.Contains('NavigationService.NavigateToChat(chat)')) { throw 'Missing chat navigation' }
Write-Output 'Profile personal chat checks passed'
