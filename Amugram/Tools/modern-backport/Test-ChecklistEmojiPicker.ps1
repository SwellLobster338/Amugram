$ErrorActionPreference = 'Stop'
$path = Join-Path $PSScriptRoot '../../Amugram/Views/Popups/ChecklistPopup.cs'
$source = [IO.File]::ReadAllText((Resolve-Path $path))
function Require([bool]$condition, [string]$message) { if (-not $condition) { throw $message } }
$ctor = $source.Substring($source.IndexOf('public ChecklistPopup('), $source.IndexOf('public Task ShowQueuedAsync') - $source.IndexOf('public ChecklistPopup('))
$picker = $source.Substring($source.IndexOf('private GlyphButton CreateEmojiButton'), $source.IndexOf('private int Limit(string name') - $source.IndexOf('private GlyphButton CreateEmojiButton'))
Require ($ctor.Contains('CreateEmojiButton(_title)') -and $ctor.Contains('DetachEmojiPicker();')) 'Title picker button / close cleanup missing.'
Require (-not $ctor.Contains('new EmojiDrawer')) 'Heavy EmojiDrawer is created before user requests it.'
Require ($source.Contains('private void Emoji_Click(') -and $picker.Contains('new EmojiDrawer')) 'Drawer is not lazily created by picker request.'
Require ($source.Contains('MinHeight = 44, MinWidth = 44') -and $source.Contains('SetName(button, Strings.Resources.Emoji)')) 'Emoji target size or localized accessibility name missing.'
Require ($source.Contains('_emojiDrawer.ItemClick += Emoji_ItemClick') -and $source.Contains('_emojiDrawer.CustomEmojiClick += Emoji_CustomEmojiClick')) 'Emoji drawer click events are not connected.'
Require ($picker.Contains('Document.Selection.SetRange(start, end)') -and $picker.Contains('CaptureEmojiSelection(target)')) 'Caret/selection is not restored before emoji insertion.'
Require ($picker.Contains('target.InsertText(value, entities)') -and $picker.Contains('TextEntityTypeCustomEmoji(id)')) 'Emoji insertion does not preserve rich custom emoji entity.'
Require ($picker.Contains('_emojiDrawer.ItemClick -= Emoji_ItemClick') -and $picker.Contains('_emojiDrawer.CustomEmojiClick -= Emoji_CustomEmojiClick')) 'Drawer events are not detached when the popup closes.'
Require ($source.Contains('Limit("checklist_task_count_max", 30)') -and $source.Contains('FilterEntities(row.Text.GetFormattedText())')) 'Task limits or rich entity save path changed.'
Require ($source.Contains('Grid.SetColumn(remove, 3)') -and $source.Contains('new GridLength(44)')) 'Task row does not reserve touch targets for emoji and remove.'
'PASS: checklist title and task emoji controls are accessible 44 DIP targets, lazily create the project drawer, restore the selected text range, preserve custom emoji entities, detach drawer events, and retain checklist limits/entity filtering.'