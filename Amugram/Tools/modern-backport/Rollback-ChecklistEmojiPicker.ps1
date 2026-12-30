$ErrorActionPreference = 'Stop'
$path = Join-Path $PSScriptRoot '../../Amugram/Views/Popups/ChecklistPopup.cs'
$path = (Resolve-Path $path).Path
$source = [IO.File]::ReadAllText($path)
function Replace-Required([string]$old, [string]$new) {
    if (-not $script:source.Contains($old)) { throw "Rollback marker missing: $old" }
    $script:source = $script:source.Replace($old, $new)
}
$start = $source.IndexOf('        private GlyphButton CreateEmojiButton(')
$end = $source.IndexOf('        private int Limit(string name, int fallback)', $start)
if ($start -lt 0 -or $end -lt 0) { throw 'Emoji picker method block missing; refusing partial rollback.' }
$source = $source.Remove($start, $end - $start)
Replace-Required "using System.Collections.Generic;`r`n" ''
Replace-Required "using Amugram.Controls.Drawers;`r`n" ''
Replace-Required "using Amugram.ViewModels.Drawers;`r`n" ''
Replace-Required "using Amugram.Views;`r`n" ''
Replace-Required "using Windows.UI.Xaml.Controls.Primitives;`r`n" ''
Replace-Required "        private Flyout _emojiFlyout;`r`n        private EmojiDrawer _emojiDrawer;`r`n        private FormattedTextBox _emojiTarget;`r`n        private int _emojiSelectionStart, _emojiSelectionEnd;`r`n" ''
$titleRow = '            var titleRow = new Grid { Margin = new Thickness(24, 8, 24, 8) };' + "`r`n" + '            titleRow.ColumnDefinitions.Add(new ColumnDefinition());' + "`r`n" + '            titleRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(44) });' + "`r`n" + '            titleRow.Children.Add(_title);' + "`r`n" + '            var titleEmoji = CreateEmojiButton(_title);' + "`r`n" + '            Grid.SetColumn(titleEmoji, 1); titleRow.Children.Add(titleEmoji);' + "`r`n" + '            header.Children.Add(titleRow);' + "`r`n"
Replace-Required $titleRow ("            _title.Margin = new Thickness(24, 8, 24, 8); header.Children.Add(_title);`r`n")
$closed = '            Closed += (sender, args) =>' + "`r`n" + '            {' + "`r`n" + '                _closed = true;' + "`r`n" + '                DetachEmojiPicker();' + "`r`n" + '            };'
Replace-Required $closed '            Closed += (sender, args) => _closed = true;'
Replace-Required "            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(44) });`r`n            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(44) });" "            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(40) });"
$emojiColumn = '            var emoji = CreateEmojiButton(text);' + "`r`n" + '            Grid.SetColumn(emoji, 2); row.Children.Add(emoji);' + "`r`n"
Replace-Required $emojiColumn ''
Replace-Required 'MinHeight = 44, MinWidth = 44,' 'MinHeight = 44, MinWidth = 40,'
Replace-Required 'Grid.SetColumn(remove, 3); row.Children.Add(remove);' 'Grid.SetColumn(remove, 2); row.Children.Add(remove);'
[IO.File]::WriteAllText($path, $source, [Text.UTF8Encoding]::new($false))