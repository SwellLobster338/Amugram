$ErrorActionPreference = 'Stop'
$chatXaml = [IO.File]::ReadAllText((Resolve-Path (Join-Path $PSScriptRoot '../../Amugram/Views/ChatView.xaml')))
$chatCode = [IO.File]::ReadAllText((Resolve-Path (Join-Path $PSScriptRoot '../../Amugram/Views/ChatView.xaml.cs')))
[xml]$chatXaml | Out-Null

$textField = [regex]::Match($chatXaml, '<chats:ChatTextBox\b(?<attributes>[^>]*)x:Name="TextField"(?<tail>[^>]*)/>').Value
if (-not $textField -or $textField -notmatch 'BorderBrush="Transparent"' -or $textField -notmatch 'BorderThickness="0"' -or $textField -notmatch 'UseSystemFocusVisuals="False"') {
    throw 'Composer text field must keep its border and system focus outline hidden.'
}

$customEmoji = [regex]::Match($chatCode, 'private async void CustomEmoji_ItemClick\(long customEmojiId, string emoji\)(?<body>[\s\S]*?)\n        }').Groups['body'].Value
if ($customEmoji -notmatch 'TextEntityTypeCustomEmoji\(customEmojiId\)' -or $customEmoji -notmatch 'TextField\.InsertText\(value' -or $customEmoji -notmatch 'TextField\.Focus\(FocusState\.Programmatic\)') {
    throw 'Custom emoji insertion must preserve the TDLib custom emoji entity and restore editor focus.'
}

'PASS: composer outline stays hidden and custom emoji insertion preserves its entity.'
