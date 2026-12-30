#requires -Version 7.2
$ErrorActionPreference = 'Stop'
$relative = 'third_party/blink/renderer/core/scroll/scrollbar_theme_aura.cc'
$manifest = Get-Content (Join-Path $PSScriptRoot 'manifest.json') -Raw | ConvertFrom-Json
$file = Join-Path (Join-Path $PSScriptRoot 'overlay') $relative
if ((Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash -ne $manifest.$relative) { throw 'Scrollbar overlay hash mismatch.' }
$s = Get-Content $file -Raw
foreach ($guard in @('!scrollbar.InForcedColorsMode()', '!scrollbar.ScrollbarThumbColor().has_value()', '!scrollbar.ScrollbarTrackColor().has_value()', 'SkColorSetRGB(21, 155, 231)')) {
    if (!$s.Contains($guard)) { throw "Missing $guard" }
}
Write-Output 'PASS: pinned native scrollbar defaults preserve author and forced colors.'
