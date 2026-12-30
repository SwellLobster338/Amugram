$ErrorActionPreference = 'Stop'
$source = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Controls/ReplyMarkupPanel.cs') -Raw
if ($source -notmatch 'InlineKeyboardButtonTypeWebApp\)\s*\{\s*button\.Glyph = "\\uE8A7";') { throw 'Web app icon missing.' }
if ($source -notmatch 'InlineKeyboardButtonTypeUrl typeUrl' -or $source -notmatch 'button\.Glyph = "\\uE143";') { throw 'URL icon changed.' }
if ($source -notmatch 'button\.Click \+= Button_Click;') { throw 'Button action binding missing.' }
'Inline web app icon contracts passed.'