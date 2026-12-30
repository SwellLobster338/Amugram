$ErrorActionPreference = 'Stop'

$projectRoot = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$popupPath = Join-Path $projectRoot 'Amugram\Views\Popups\GiftMarketPopup.cs'
$popup = Get-Content -LiteralPath $popupPath -Raw

$match = [regex]::Match($popup, 'new\s+SearchGiftsForResale\s*\((?<args>[\s\S]*?)\)\s+as\s+GiftsForResale')
if (-not $match.Success) { throw 'GiftMarketPopup no longer has the expected SearchGiftsForResale request.' }
$args = ($match.Groups['args'].Value -replace '\s+', ' ').Trim().TrimEnd(')')

if ($args -match '(?i)(?:^|,\s*)null(?:\s*,|$)') { throw 'SearchGiftsForResale must not pass null for a string or other request parameter.' }
if ($args -notmatch '^new long\[\]\s*\{\s*_giftId\s*\}\s*,\s*string\.Empty\s*,\s*order\s*,\s*false\s*,\s*false\s*,\s*true\s*,\s*false\s*,\s*false\s*,\s*new UpgradedGiftAttributeId\[0\]\s*,\s*_offset\s*,\s*30$') {
    throw "Gift resale query arguments changed unexpectedly: $args"
}

Write-Output 'PASS: Gift market supplies the non-null string query and expected pagination/filter arguments to SearchGiftsForResale.'
