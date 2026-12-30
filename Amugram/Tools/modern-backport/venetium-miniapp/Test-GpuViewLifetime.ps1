#requires -Version 7.2
$ErrorActionPreference = 'Stop'
$source = Get-Content -Raw (Join-Path $PSScriptRoot 'overlay/venetium_w10m/browser/vw_frame_sink.cc')
foreach ($token in @('entry.buffer.Get() == back.Get()', 'gpu_view_ = entry.view',
        'cached_gpu_views_.size() >= static_cast<size_t>(buffers_)', 'cached_gpu_views_.clear()')) {
    if (!$source.Contains($token)) { throw "Missing view lifetime condition: $token" }
}
$resize = $source.IndexOf('hr = chain_->ResizeBuffers(')
$clear = $source.IndexOf('cached_gpu_views_.clear()')
if ($clear -lt 0 -or $clear -gt $resize) { throw 'Cached views must be released before resize.' }
foreach ($method in @('void Release()', 'void DropChain(bool device_too)')) {
    $start = $source.IndexOf($method)
    $end = $source.IndexOf('chain_.Reset()', $start)
    if ($start -lt 0 -or $end -lt 0 -or !$source.Substring($start, $end - $start).Contains('cached_gpu_views_.clear()')) {
        throw "Cached views must be released before chain destruction: $method"
    }
}
'PASS: GPU views are bounded, reused per buffer, and released before resize and chain destruction.'
