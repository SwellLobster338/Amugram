$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../..'
$patch = Get-Content -Raw (Join-Path $PSScriptRoot 'venetium-image-cache-diagnostics.patch')
$hostSource = Get-Content -Raw (Join-Path $root 'Amugram.Native.Venetium/engine/EngineHost.cpp')
foreach ($fragment in @('scanned == 256', 'data->decode.is_locked()', 'data->HasUploadedData()', 'next_sample.compare_exchange_strong', 'vw_image_sample=')) {
    if (!$patch.Contains($fragment)) { throw "Missing image diagnostic: $fragment" }
}
foreach ($fragment in @('webapp: memory image_sample=%u locked=%llu uploaded=%llu scanned=%u truncated=%u%c', 'sample < 4 && scanned <= 256 && truncated <= 1', 'engine_image_memory sample=%u')) {
    if (!$hostSource.Contains($fragment)) { throw "Missing host validation: $fragment" }
}
Write-Output 'PASS: bounded image diagnostic contract.'
