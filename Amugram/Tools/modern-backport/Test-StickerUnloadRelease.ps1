$ErrorActionPreference = 'Stop'
$root = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$source = Get-Content (Join-Path $root 'Amugram/Controls/InlineEmojiPlayback.cs') -Raw
$unloaded = [regex]::Match($source, '(?s)view\.Unloaded\s*\+=\s*\(s, e\)\s*=>\s*\{(.*?)\n\s*\};').Groups[1].Value
foreach ($pattern in @(
    'entry\.OutsideViewportSince = null',
    'entry\.StickerPlayback && entry\.ReleaseDecoder != null && !entry\.DecoderReleased',
    'entry\.DecoderReleased = entry\.ReleaseDecoder\(\)',
    'Entries\.Remove\(entry\)'
)) {
    if ($unloaded -notmatch $pattern) { throw "Missing unload release contract: $pattern" }
}
if ($unloaded.IndexOf('entry.ReleaseDecoder()') -gt $unloaded.IndexOf('Entries.Remove(entry)')) {
    throw 'Decoder release must precede removal from the visibility registry.'
}
Write-Output 'PASS: recycled sticker decoders released before unregistering.'
