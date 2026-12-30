$ErrorActionPreference = 'Stop'
$control = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Controls/MasterDetailView.cs') -Raw
$main = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Views/MainPage.xaml.cs') -Raw
$suspend = [regex]::Match($control, '(?s)public void SuspendMasterForMiniApp\(\).*?\n        \}')
if (!$suspend.Success -or !$suspend.Value.Contains('_miniAppMasterSuspendRequested = true;') -or
    !$suspend.Value.Contains('TrySuspendMasterForMiniApp();')) {
    throw 'Mini App suspension request must survive navigation visibility ordering.'
}
$attempt = [regex]::Match($control, '(?s)private void TrySuspendMasterForMiniApp\(\).*?\n        \}')
if (!$attempt.Success -or !$attempt.Value.Contains('MasterPresenter?.Visibility != Visibility.Collapsed') -or
    !$attempt.Value.Contains('CurrentState != MasterDetailState.Minimal') -or
    !$attempt.Value.Contains('DetailFrame?.CurrentSourcePageType != typeof(MiniAppPage)') -or
    !$attempt.Value.Contains('Content = null;') -or $attempt.Value.Contains('DetailFrame.Content')) {
    throw 'Only the hidden master content may be disconnected for a compact Mini App.'
}
$restore = [regex]::Match($control, '(?s)public void RestoreMasterAfterMiniApp\(\).*?\n        \}')
if (!$restore.Success -or !$restore.Value.Contains('if (Content == null) Content = content;') -or
    !$restore.Value.Contains('_miniAppMasterSuspendRequested = false;') -or
    !$control.Contains('if (e.SourcePageType != typeof(MiniAppPage)) RestoreMasterAfterMiniApp();') -or
    !$control.Contains('private void OnUnloaded(object sender, RoutedEventArgs e) => RestoreMasterAfterMiniApp();') -or
    @([regex]::Matches($control, 'TrySuspendMasterForMiniApp\(\);')).Count -lt 4) {
    throw 'The original master tree must return on navigation and unload.'
}
$release = $main.IndexOf('page.ItemsSource = null;', $main.IndexOf('private void UpdateMiniAppChatLists('))
$detach = $main.IndexOf('MasterDetail.SuspendMasterForMiniApp();', $release)
if ($release -lt 0 -or $detach -le $release) {
    throw 'Release realized list items before disconnecting the master tree.'
}
Write-Output 'PASS: hidden Mini App master tree detaches and restores without changing the detail Frame.'
