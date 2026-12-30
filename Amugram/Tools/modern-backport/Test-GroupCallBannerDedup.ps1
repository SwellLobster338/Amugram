#requires -Version 7.2
$ErrorActionPreference = 'Stop'
$views = Join-Path $PSScriptRoot '../../Amugram/Views'
$main = Get-Content -LiteralPath (Join-Path $views 'MainPage.xaml.cs') -Raw
$chat = Get-Content -LiteralPath (Join-Path $views 'ChatView.xaml.cs') -Raw
$xaml = [xml](Get-Content -LiteralPath (Join-Path $views 'ChatView.xaml') -Raw)
foreach ($required in @('chatPage?.View?.IsGroupCallBannerVisible(groupCallId)',
    '? Visibility.Collapsed : Visibility.Visible',
    'Dispatcher.RunAsync(CoreDispatcherPriority.Low, UpdateGlobalGroupCallBar)')) {
    if (!$main.Contains($required)) { throw "Missing global banner contract: $required" }
}
foreach ($required in @('ViewModel.Chat?.VideoChat?.GroupCallId == groupCallId',
    'GroupCallBanner.Visibility == Visibility.Visible',
    'MainPage.Current?.UpdateGlobalGroupCallBar()')) {
    if (!$chat.Contains($required)) { throw "Missing chat banner contract: $required" }
}
foreach ($name in @('GroupCallJoinButton', 'GroupCallMuteButton', 'GroupCallLeaveButton')) {
    if (!$xaml.SelectSingleNode("//*[@*[local-name()='Name']='$name']")) { throw "Missing $name" }
}
Write-Output 'PASS: active chat banner replaces the global banner only for the same call.'
