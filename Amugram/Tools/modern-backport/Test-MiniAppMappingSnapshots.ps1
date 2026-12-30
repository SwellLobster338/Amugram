param()
$ErrorActionPreference = 'Stop'

$source = Join-Path $PSScriptRoot 'venetium-miniapp/overlay/venetium_w10m/capi/venetium_w10m_capi.cc'
$text = Get-Content -LiteralPath $source -Raw
$start = $text.IndexOf('VW_EXPORT void venetium_w10m_memory_status(')
if ($start -lt 0) { throw 'Memory status export not found.' }
$end = $text.IndexOf('VW_EXPORT ', $start + 1)
if ($end -lt 0) { $end = $text.Length }
$status = $text.Substring($start, $end - $start)
$post = $status.IndexOf('Post(base::BindOnce(')
if ($post -lt 0) { throw 'Browser task post not found.' }
$sampling = $status.Substring(0, $post)
$queued = $status.Substring($post)

foreach ($required in @(
    'browser_running()', '--vw-no-initial-tab', 'static std::atomic<unsigned> mapped_stages{0}',
    'sample.app >= 275', 'sample.app >= 330 ? 3u : 1u', 'mapped_stages.fetch_or(wanted)',
    'if (!(previous & 1u)) LogMappedSnapshot(0, sample.app)',
    'if ((wanted & 2u) && !(previous & 2u)) LogMappedSnapshot(1, sample.app)'
)) {
    if (!$sampling.Contains($required)) { throw "Missing bounded sampling contract: $required" }
}
if ($sampling.Contains('browser->selected()')) { throw 'Sampling must not depend on the browser UI queue.' }
foreach ($required in @('--vw-memory-snapshot', 'CreateProcessDump(')) {
    if (!$queued.Contains($required)) { throw "Full profiling must remain separately gated: $required" }
}
if ($sampling.Contains('CreateProcessDump(')) { throw 'Full profiling must not run on the sampling thread.' }
Write-Output 'PASS: bounded mapping snapshots run before browser posting; full profiling remains gated.'
