#requires -Version 7.2
$ErrorActionPreference = 'Stop'
$source = Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot '../../Amugram/Views/MainPage.xaml.cs')
$xaml = Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot '../../Amugram/Views/MainPage.xaml')
$chat = Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot '../../Amugram/Views/ChatView.xaml.cs')
if ($xaml -notmatch '(?s)x:Name="GlobalGroupCallPanelLeaveContainer".*?Click="GlobalGroupCallPanelLeave_Click".*?Additional.BackportText422') { throw 'Full-screen leave button is not wired to the handler' }
if (!$chat.Contains('MainPage.Current?.OpenGlobalGroupCallPanel(chat, _groupCallPanelState)')) { throw 'Chat no longer opens the global call surface' }
$start = $source.IndexOf('private async void GlobalGroupCallPanelLeave_Click')
$end = $source.IndexOf('private void HomeChatsList_StartupFirstChatRowPopulating', $start)
if ($start -lt 0 -or $end -lt 0) { throw 'Leave handler not found' }
$handler = $source.Substring($start, $end - $start)
foreach ($required in @('MessagePopup.ShowAsync', 'ContentDialogResult.Primary', 'ContentDialogResult.Secondary', 'ActiveGroupCallId != callId', 'new EndGroupCall(callId)', '_voipService.LeaveGroupCall()', 'SetGlobalGroupCallPanelVisibility(Visibility.Collapsed)', 'finally { _groupCallLeavePromptOpen = false; }')) {
    if (!$handler.Contains($required)) { throw "Missing leave safeguard: $required" }
}
if ($handler.Contains('Windows.UI.Popups.MessageDialog')) { throw 'Unexpected platform dialog in leave handler' }
Write-Output 'PASS: leave handler uses queued confirmation, verifies call identity and closes the panel.'
