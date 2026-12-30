$ErrorActionPreference = 'Stop'
$source = Get-Content -Raw (Join-Path $PSScriptRoot '../../Amugram/Controls/Messages/MessageBubble.xaml.cs')
$pattern = '(?s)Foreground = reaction\.IsChosen\s*\?\s*GetBrush\("MessageForegroundLinkBrush"\)\s*:\s*GetBrush\("MessageForegroundBrush"\)'
if ($source -notmatch $pattern) { throw 'Reaction count must use readable message foreground when unchosen and link foreground when chosen.' }
Write-Output 'Reaction counter contrast contract passed.'
