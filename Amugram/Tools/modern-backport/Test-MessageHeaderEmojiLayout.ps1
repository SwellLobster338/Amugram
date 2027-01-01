$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../../Amugram/Controls/Messages'
$xaml = Get-Content (Join-Path $root 'MessageBubble.xaml') -Raw
$code = Get-Content (Join-Path $root 'MessageBubble.xaml.cs') -Raw
if ($xaml -notmatch '(?s)HeaderNamePanel.*?HeaderLabel.*?HeaderEmojiStatusHost.*?AdminBadge' -or
    $xaml -notmatch '(?s)HeaderEmojiStatusHost" Grid.Column="1"' -or
    $code -notmatch 'HeaderEmojiStatusHost.Child = holder' -or
    $code -notmatch 'oldStatus.Tag = null' -or
    $code -notmatch 'HeaderEmojiStatusHost.Child = null' -or
    $code -notmatch 'HeaderNamePanel.Margin = new Thickness\(28' -or
    $code -match '(?s)private void AppendEmojiStatus\([^}]+target.Inlines.Add') {
    throw 'Header status must occupy its own column and reset on recycle.'
}
Write-Output 'PASS: message header name, emoji status and admin badge have separate layout.'
