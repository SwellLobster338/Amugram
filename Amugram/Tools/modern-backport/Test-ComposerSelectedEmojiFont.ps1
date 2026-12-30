$ErrorActionPreference = 'Stop'

$chatXaml = [IO.File]::ReadAllText((Resolve-Path (Join-Path $PSScriptRoot '../../Amugram/Views/ChatView.xaml')))
$chatTextBox = [IO.File]::ReadAllText((Resolve-Path (Join-Path $PSScriptRoot '../../Amugram/Controls/Chats/ChatTextBox.cs')))
$formattedTextBox = [IO.File]::ReadAllText((Resolve-Path (Join-Path $PSScriptRoot '../../Amugram/Controls/FormattedTextBox.cs')))
[xml]$chatXaml | Out-Null

$textField = [regex]::Match($chatXaml, '<chats:ChatTextBox\b(?<attributes>[^>]*)x:Name="TextField"(?<tail>[^>]*)/>').Value
if (-not $textField) {
    throw 'The chat composer RichEditBox was not found.'
}
if ($textField -match 'FontFamily="\{ThemeResource EmojiThemeFontFamily\}"') {
    throw 'The composer must inherit the standard UI font instead of applying an emoji font to all text.'
}

if ($chatTextBox -notmatch 'ApplySelectedEmojiFace\(start, inserted\)' -or
    $chatTextBox -notmatch 'ApplySelectedEmojiFace\(start, text\)' -or
    $chatTextBox -notmatch 'EmojiFontFallback\.SplitSelectedEmoji\(value\)' -or
    $chatTextBox -notmatch 'InsertText\(text\);') {
    throw 'Picker insertion and plain-text paste must style only detected emoji runs.'
}
if ($chatTextBox -notmatch 'RestoreCaretFace\(originalFace\)' -or
    $chatTextBox -notmatch 'face\.IndexOf\(') {
    throw 'Emoji insertion must restore the caret face and isolate the embedded font face name.'
}

if ($formattedTextBox -notmatch 'ApplySelectedEmojiFace\(replacementStart, replacement\)' -or
    $formattedTextBox -notmatch 'Document\.Selection\.CharacterFormat\.Name = originalFace') {
    throw 'Emoticon auto-replacement must style only its emoji and restore the following typing face.'
}

'PASS: composer text inherits the standard UI font, while picker, paste and emoticon emoji use per-run faces.'
