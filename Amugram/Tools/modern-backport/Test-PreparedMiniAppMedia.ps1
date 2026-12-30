#requires -Version 7.2
$ErrorActionPreference = 'Stop'
$source = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Views/MiniAppPage.cs') -Raw
foreach ($pattern in @(
    'MessageAudio audio && audio.Audio != null',
    'MessageDocument document && document.Document != null',
    'MessageSticker sticker && sticker.Sticker != null',
    'BuildPreparedMediaLabel',
    'MessageSendOptions\(null, false, false, false, false, 0, false, null, 0, 0, true\)',
    'confirmation.ShowAsync\(\)',
    'picker.PickAsync',
    'prepared.InlineQueryId, resultId, false'
)) {
    if (!$source.Contains($pattern) -and $source -notmatch $pattern) { throw "Missing prepared media contract: $pattern" }
}
Write-Output 'PASS: prepared media previews retain explicit confirmation and original inline result sending.'
