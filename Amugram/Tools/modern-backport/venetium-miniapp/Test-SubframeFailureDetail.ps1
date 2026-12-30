$ErrorActionPreference = 'Stop'
$overlay = Join-Path $PSScriptRoot 'overlay'
$relative = 'venetium_w10m/browser/vw_tab.cc'
$source = Get-Content -LiteralPath (Join-Path $overlay $relative) -Raw
$header = Get-Content -LiteralPath (Join-Path $overlay 'venetium_w10m/browser/vw_tab.h') -Raw
foreach ($required in @(
    'NoteSubframeFailure(0, info.net_error, info.http_status_code,',
    'NoteSubframeFailure(1, net_error, http_status,',
    'GetResponseHeaders()',
    'safe_net = net_error >= -999 && net_error <= 0 ? net_error : -1000',
    'http_status >= 100 && http_status <= 599',
    'resource.IsSameOriginWith(document)',
    'webapp: subframe detail stage=%s net=%d http=%d origin=%s',
    'constexpr const char* stages[] = {"resource", "navigation"}',
    'constexpr const char* relations[] = {"same", "cross", "unknown"}',
    'diagnostic_subframe_count_ = 0;'
)) {
    if (!$source.Contains($required)) { throw "Missing subframe diagnostic guard: $required" }
}
if (!$header.Contains('SubframeFailureKey diagnostic_subframe_keys_[8]{};') -or
    !$source.Contains('if (stage > 1 || diagnostic_subframe_count_ >= 8) return;')) {
    throw 'Subframe diagnostics must be bounded per primary document.'
}
$manifest = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'manifest.json') -Raw | ConvertFrom-Json
foreach ($file in @($relative, 'venetium_w10m/browser/vw_tab.h')) {
    $actual = (Get-FileHash -LiteralPath (Join-Path $overlay $file) -Algorithm SHA256).Hash
    if ($actual -ne $manifest.$file) { throw "Manifest hash mismatch: $file" }
}
Write-Output 'PASS: bounded numeric subframe diagnostics and overlay hashes validated.'
