$ErrorActionPreference = 'Stop'
$source = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Controls/ChatsListView.cs'))
$cell = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Controls/Cells/ChatCell.xaml.cs'))

function Require([bool]$condition, [string]$message) {
    if (-not $condition) { throw $message }
}

Require ($source.Contains('if (args.InRecycleQueue)') -and $source.Contains('args.ItemContainer.Tag = null;')) 'Recycling must invalidate deferred row work.'
Require ($source.Contains('args.Phase == 0') -and $source.Contains('args.RegisterUpdateCallback(2, OnContainerContentChanging);')) 'The first row phase must schedule the later rich pass.'
Require ($source.Contains('content.UpdateChatFast(')) 'Phase zero must populate the lightweight chat row.'
Require ($source.Contains('args.Phase == 2 && ReferenceEquals(args.ItemContainer.Tag, chat)')) 'The rich pass must reject stale callbacks after recycling.'
Require ($source.IndexOf('args.Phase == 0') -lt $source.IndexOf('args.ItemContainer.Tag = chat;')) 'The container must be tagged only when its new phase-0 item is assigned.'
Require ($source.Contains('content.UpdateChat(ViewModel.ProtoService, ViewModel, chat, DisplayedChatList ?? ViewModel.Items.ChatList);')) 'Phase two must still run the complete row update.'
Require ($cell.Contains('public void UpdateChatFast(')) 'The fast row entry point must exist.'
$fastStart = $cell.IndexOf('public void UpdateChatFast(')
$fastEnd = $cell.IndexOf('public void UpdateMessage(', $fastStart)
Require ($fastStart -ge 0 -and $fastEnd -gt $fastStart) 'The fast row implementation could not be located.'
$fast = $cell.Substring($fastStart, $fastEnd - $fastStart)
Require ($fast.Contains('_chat = chat;') -and $fast.Contains('TitleLabel.Text = _protoService.GetTitle(chat);')) 'Phase zero must set the row identity and title directly.'
Require ($fast.Contains('UpdateChatLastMessage(chat, position, false, false, measureStartup);')) 'Fast realization must defer custom emoji composition and minithumbnails while retaining bounded phase timing.'
Require ($fast.Contains('UpdateChatActions(chat, null, false);')) 'Typing state must be cleared without querying transient actions in phase zero.'
Require ($fast.Contains('UpdateForumMode(chat, false);')) 'Forum topic requests must be deferred until the rich pass.'
Require ($fast.Contains('MutedIcon.Visibility = Visibility.Collapsed;')) 'Muted decoration must be reset while phase two is pending.'
Require (-not $fast.Contains('UpdateNotificationSettings(')) 'Notification settings must remain outside the fast realization path.'
Require ($cell.Contains('UpdateChatLastMessage(chat, position, !fast);')) 'The full update path must preserve the deferred preview flag.'
Require ($cell.Contains('UpdateChatActions(chat, _protoService.GetChatActions(chat.Id), !fast);')) 'The full update path must still populate typing state.'
Require ($cell.Contains('UpdateForumMode(chat, !fast);')) 'The full update path must preserve deferred forum topic requests.'
Require ($cell.Contains('private void ClearCustomEmojiBrief()')) 'The fast pass must clear recycled custom emoji visuals safely.'

'PASS: chat rows now populate cheaply in phase 0, render rich previews/forum topics in phase 2, and reject recycled-container callbacks.'
