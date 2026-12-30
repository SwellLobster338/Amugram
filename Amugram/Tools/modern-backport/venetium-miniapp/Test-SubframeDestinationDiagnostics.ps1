$ErrorActionPreference = 'Stop'
$overlay = Join-Path $PSScriptRoot 'overlay'
$path = Join-Path $overlay 'venetium_w10m/browser/vw_tab.cc'
$source = [IO.File]::ReadAllText($path)
$start = $source.IndexOf('if (render_frame_host != contents_->GetPrimaryMainFrame()) {')
$firstError = $source.IndexOf('  const bool network_error = info.net_error < 0;', $start + 1)
$end = $source.IndexOf('  const bool network_error = info.net_error < 0;', $firstError + 1)
if ($start -lt 0 -or $end -lt 0) { throw 'Subframe branch missing' }
$branch = $source.Substring($start, $end - $start)
foreach ($fragment in @(
    'if (network_error || http_error)',
    'case Destination::kScript:', 'destination_name = "script"',
    'case Destination::kImage:', 'destination_name = "image"',
    'case Destination::kStyle:', 'destination_name = "style"',
    'case Destination::kDocument:', 'case Destination::kFrame:',
    'case Destination::kIframe:', 'destination_name = "document"',
    'case Destination::kEmpty:', 'destination_name = "fetch"',
    'destination_name = "other"',
    '1u << (16 + destination * 2 + (network_error ? 0 : 1))',
    'if (!(diagnostic_resource_mask_ & destination_bit))',
    'webapp: subframe destination=%s failure=%s',
    'network_error ? "network" : "http"'
)) {
    if (!$branch.Contains($fragment)) { throw "Subframe diagnostic missing: $fragment" }
}
if ($branch.Contains('info.original_url.spec()') -or $branch.Contains('GetURL().spec()')) {
    throw 'Raw URL in subframe diagnostic branch'
}
if (!$source.Contains('diagnostic_resource_mask_ = 0;')) {
    throw 'Diagnostic categories must reset on main-frame navigation'
}
$manifest = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'manifest.json') -Raw | ConvertFrom-Json
if ((Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash -ne $manifest.'venetium_w10m/browser/vw_tab.cc') {
    throw 'Overlay hash mismatch'
}
Write-Output 'PASS: bounded sanitized subframe request destination diagnostics.'
