$ErrorActionPreference = 'Stop'
$app = Join-Path $PSScriptRoot '../../Amugram'
$xaml = Get-Content -Raw (Join-Path $app 'Views/ChatView.xaml')
$service = Get-Content -Raw (Join-Path $app 'Controls/Messages/MessageService.cs')
$templates = [regex]::Matches($xaml, '(?s)<DataTemplate x:Key="ServiceMessage(?:Photo)?Template">.*?</DataTemplate>')
if ($templates.Count -ne 2) { throw 'Expected both service message templates.' }
foreach ($template in $templates) { if ($template.Value.Contains('EmojiThemeFontFamily')) { throw 'Service message prose must inherit standard UI font.' } }
if (!$service.Contains('AppendEmojiAwareInlines(span.Inlines, text)') -or !$service.Contains('SplitSelectedEmoji(styled.Text)')) { throw 'Service message entities must use per-emoji font runs.' }
Write-Output 'Service message font isolation contract passed.'
