$ErrorActionPreference = 'Stop'
$app = Join-Path $PSScriptRoot '../../Amugram'
$xaml = Get-Content -Raw (Join-Path $app 'Controls/Messages/MessageBubble.xaml')
$code = Get-Content -Raw (Join-Path $app 'Controls/Messages/MessageBubble.xaml.cs')
$rich = Get-Content -Raw (Join-Path $app 'Controls/Messages/MessageBubble.Rich.cs')
if ($xaml.Contains('{ThemeResource EmojiThemeFontFamily}')) { throw 'Message/header XAML must inherit the standard UI font.' }
if ($code.Contains('FontFamily = Message.FontFamily') -or $rich.Contains('FontFamily = Message.FontFamily')) { throw 'Message rich-text containers must not force emoji font on prose.' }
if (!$code.Contains('AppendSelectedEmojiInlines(target, text)') -or !$code.Contains('SplitSelectedEmoji(styled.Text)')) { throw 'Message entities must set selected font only on emoji runs.' }
Write-Output 'Message font isolation contract passed.'
