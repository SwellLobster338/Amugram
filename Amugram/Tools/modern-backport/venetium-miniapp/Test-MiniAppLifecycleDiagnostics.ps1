$ErrorActionPreference = 'Stop'
$overlay = Join-Path $PSScriptRoot 'overlay'
$tab = Get-Content -LiteralPath (Join-Path $overlay 'venetium_w10m/browser/vw_tab.cc') -Raw
$header = Get-Content -LiteralPath (Join-Path $overlay 'venetium_w10m/browser/vw_tab.h') -Raw
$frame = Get-Content -LiteralPath (Join-Path $overlay 'venetium_w10m/renderer/vw_webapp_frame_observer.cc') -Raw
foreach ($note in @(
    'webapp: lifecycle stage=nav_start',
    'webapp: lifecycle stage=nav_redirect',
    'webapp: lifecycle stage=nav_ready authorized=0',
    'webapp: lifecycle stage=nav_ready authorized=%d',
    'webapp: lifecycle stage=nav_finish committed=%d error=%d authorized=%d'
)) {
    if (!$tab.Contains($note)) { throw "Missing navigation lifecycle note: $note" }
}
if (!$header.Contains('bool diagnostic_redirect_noted_ = false;') -or
    !$tab.Contains('!diagnostic_redirect_noted_') -or
    !$tab.Contains('diagnostic_redirect_noted_ = true;')) {
    throw 'Main-frame redirect logging must be bounded.'
}
if (!$header.Contains('unsigned diagnostic_lifecycle_count_ = 0;') -or
    ([regex]::Matches($tab, 'diagnostic_lifecycle_count_ < 96')).Count -ne 5) {
    throw 'Navigation lifecycle logging must have a per-tab limit.'
}
if (!$tab.Contains('pending.has_value()')) { throw 'Ready-to-commit result must be boolean.' }
if (!$frame.Contains('webapp: lifecycle stage=context_release')) {
    throw 'Missing renderer context release note.'
}
$manifest = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'manifest.json') -Raw | ConvertFrom-Json
foreach ($file in @('venetium_w10m/browser/vw_tab.cc',
                   'venetium_w10m/browser/vw_tab.h',
                   'venetium_w10m/renderer/vw_webapp_frame_observer.cc')) {
    $actual = (Get-FileHash -LiteralPath (Join-Path $overlay $file) -Algorithm SHA256).Hash
    if ($actual -ne $manifest.$file) { throw "Manifest hash mismatch: $file" }
}
Write-Output 'PASS: bounded Mini App lifecycle diagnostics and overlay hashes validated.'
