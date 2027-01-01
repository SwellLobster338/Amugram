$ErrorActionPreference = 'Stop'
$source = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Views/ChatView.xaml.cs'))
$start = $source.IndexOf('private async void Attach_Click(')
$end = $source.IndexOf('private void AttachPickerFlyout_ItemClick(', $start)
if ($start -lt 0 -or $end -le $start) { throw 'Attachment handler not found.' }
$handler = $source.Substring($start, $end - $start)
foreach ($required in @('StickersPanelMode.Overlay', 'StickersPanelMode.Mobile', 'Collapse_Click(StickersPanel, null);', 'flyout.ShowAt(')) {
    if (!$handler.Contains($required)) { throw "Missing composer panel contract: $required" }
}
if ($handler.IndexOf('Collapse_Click(') -gt $handler.IndexOf('flyout.ShowAt(')) { throw 'Close the panel before showing the attachment flyout.' }
if ($handler.Contains('HideStickers();')) { throw 'Attachment must not focus the text field while closing the panel.' }
Write-Output 'PASS: attachment flyout closes the mobile emoji/sticker panel without requesting text focus.'
