#requires -Version 7.2
$ErrorActionPreference = 'Stop'
$r = Join-Path $PSScriptRoot '../../Amugram'
$emoji = Get-Content "$r/Controls/Drawers/EmojiDrawer.xaml" -Raw
$media = Get-Content "$r/Views/Chats/ChatSharedMediaView.xaml" -Raw
[xml]$e = $emoji
[xml]$m = $media
$field = $e.SelectSingleNode("//*[@*[local-name()='Name']='FieldEmoji']")
if ($field.GetAttribute('VerticalContentAlignment') -ne 'Center') { throw 'Emoji input alignment missing.' }
if ($media -notmatch 'Margin="6,0"' -or $media -notmatch 'FontFamily="\{ThemeResource ContentControlThemeFontFamily\}"') { throw 'Shared media alignment missing.' }
Write-Output 'PASS: emoji search and shared media text alignment contracts.'
