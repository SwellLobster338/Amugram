$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../..'
$patch = Get-Content -Raw (Join-Path $PSScriptRoot 'venetium-software-image-cache-diagnostics.patch')
$hostSource = Get-Content -Raw (Join-Path $root 'Amugram.Native.Venetium/engine/EngineHost.cpp')
foreach ($fragment in @('scanned == 256', 'entry->memory', 'entry->is_locked', 'vw_sw_image_sample=', 'next_sample.compare_exchange_strong')) {
    if (!$patch.Contains($fragment)) { throw "Missing software image diagnostic: $fragment" }
}
foreach ($fragment in @('webapp: memory sw_image_sample=%u allocated=%llu locked=%llu scanned=%u truncated=%u%c', 'engine_sw_image_memory sample=%u')) {
    if (!$hostSource.Contains($fragment)) { throw "Missing host validation: $fragment" }
}
Write-Output 'PASS: bounded software image diagnostic contract.'
