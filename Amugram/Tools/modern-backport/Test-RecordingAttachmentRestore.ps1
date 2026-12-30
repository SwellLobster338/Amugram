#requires -Version 7.2
$ErrorActionPreference = 'Stop'
$source = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Views/ChatView.xaml.cs') -Raw
if ($source.Contains('_attachVisibilityBeforeRecording')) { throw 'Stale attachment visibility snapshot remains.' }
foreach ($required in @(
    'private void RestoreComposerAttachmentVisibility()',
    'btnVoiceMessage.IsRecording ||',
    'VideoReviewPanel.Visibility == Visibility.Visible',
    'RestoreComposerAttachmentVisibility();'
)) {
    if (!$source.Contains($required)) { throw "Missing composer safeguard: $required" }
}
if ([regex]::Matches($source, 'RestoreComposerAttachmentVisibility\(\);').Count -lt 3) {
    throw 'Expected restoration on stop, review close and terminal reset.'
}
Write-Output 'PASS: recording attachment restoration uses current composer state.'
