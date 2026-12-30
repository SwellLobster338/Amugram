$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../../Amugram'
$code = Get-Content (Join-Path $root 'Controls/Cells/ChatCell.xaml.cs') -Raw
if ($code -notmatch 'ForumTopicsPanel.Children.Count >= 2') { throw 'Forum previews must limit chip count' }
if ($code -notmatch 'MaxWidth = 72,\s*TextWrapping = TextWrapping.NoWrap,\s*TextTrimming = TextTrimming.CharacterEllipsis') { throw 'Forum preview labels must fit one line' }
