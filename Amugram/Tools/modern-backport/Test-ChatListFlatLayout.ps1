$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../../Amugram'
$cell = Get-Content -Raw (Join-Path $root 'Controls/Cells/ChatCell.xaml')
$styles = Get-Content -Raw (Join-Path $root 'Common/CommonStyles.xaml')
$style = [regex]::Match($styles, '(?s)<Style x:Key="ChatListToggleButtonStyle"[\s\S]*?<Style x:Name="TextDeleteButtonStyle"').Value
if (!$style -or $style -match 'BorderPresenter|ListViewItemRevealBorder|ListViewItemRevealBackground') {
    throw 'Chat rows must not draw a reveal border'
}
if ($cell -match 'x:Name="RowSeparator"') { throw 'Chat rows must not draw separators' }
$dropMargin = [regex]::Match($cell, '(?s)x:Name="DropVisual".*?Margin="([^"]+)"').Groups[1].Value
if (!$dropMargin -or [double]($dropMargin -split ',')[1] -lt 0) {
    throw 'Chat drop cue must stay inside the row height'
}
if ($cell -notmatch 'MinHeight="56"[^>]*Padding="0,0,12,0"' -or $cell -notmatch 'x:Name="TitleLabel"' -or $cell -notmatch 'x:Name="UnreadBadge"') {
    throw 'Chat row layout or status is missing'
}
Write-Output 'PASS: chat rows use a flat layout with visible identity and status'

if ($cell -notmatch 'x:Name="PhotoPanel"\s+Width="52"\s+Height="52"' -or
    $cell -notmatch 'x:Name="PhotoColumn" Width="76"' -or
    $cell -notmatch 'x:Name="PhotoPanel"[\s\S]{0,100}?Margin="10,0,10,0"') {
    throw 'Chat avatars must use the compact 52 DIP layout with the current title gap'
}
$code = Get-Content -Raw (Join-Path $root 'Controls/Cells/ChatCell.xaml.cs')
if ($code -notmatch 'class ChatCellAutomationPeer' -or $code -notmatch 'protected override string GetNameCore\(\)') {
    throw 'The compact row must retain an accessible chat name'
}
if ($cell -notmatch 'x:Name="BriefInfo"[\s\S]{0,500}?Margin="0,0,4,0"' -or
    $cell -notmatch 'x:Name="TimeLabel"[\s\S]{0,220}?MaxWidth="72"' -or
    $cell -notmatch 'x:Name="PreviewStatusPanel"') {
    throw 'Chat title, preview and trailing status must keep compact aligned columns'
}
$code = Get-Content -Raw (Join-Path $root 'Controls/Cells/ChatCell.xaml.cs')
if ($code -match 'TypeIcon.Visibility = Visibility.Visible' -or
    $code -notmatch 'UpdateChatIsMarkedAsUnread\(Chat chat\)\s*\{\s*UpdateChatReadInbox\(chat\)') {
    throw 'Chat rows must hide leading type icons and refresh manual unread state'
}
if ($cell -notmatch 'x:Name="PeerIdentityPanel"[^\r\n]*HorizontalAlignment="Stretch"' -or
    $cell -notmatch 'Background="\{ThemeResource ChatUnreadBadgeMutedBrush\}"' -or
    $cell -notmatch 'Binding ElementName=MutedIcon, Path=Visibility') {
    throw 'Chat identity and muted badge must follow the visible state'
}
