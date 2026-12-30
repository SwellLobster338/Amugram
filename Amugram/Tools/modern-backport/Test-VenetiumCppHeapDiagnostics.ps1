$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../..'
$patch = Get-Content -Raw (Join-Path $PSScriptRoot 'venetium-cpp-heap-diagnostics.patch')
$hostSource = Get-Content -Raw (Join-Path $root 'Amugram.Native.Venetium/engine/EngineHost.cpp')
foreach ($fragment in @('GetCppHeap()', 'CollectStatistics(cppgc::HeapStatistics::kBrief)', 'stats.committed_size_bytes', 'stats.resident_size_bytes', 'stats.used_size_bytes', 'stats.pooled_memory_size_bytes')) {
    if (!$patch.Contains($fragment)) { throw "Missing cpp heap diagnostic: $fragment" }
}
foreach ($fragment in @('webapp: memory cpp_sample=%u present=%u committed=%llu resident=%llu used=%llu pooled=%llu%c', 'sample < 4 && present <= 1', 'engine_cpp_memory sample=%u')) {
    if (!$hostSource.Contains($fragment)) { throw "Missing host validation: $fragment" }
}
Write-Output 'PASS: brief cpp heap diagnostic contract.'
