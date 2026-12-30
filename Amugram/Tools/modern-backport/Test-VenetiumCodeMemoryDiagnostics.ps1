$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../..'
$hostSource = Get-Content -Raw (Join-Path $root 'Amugram.Native.Venetium/engine/EngineHost.cpp')
$patch = Get-Content -Raw (Join-Path $PSScriptRoot 'venetium-v8-code-stats.patch')
foreach ($fragment in @('GetHeapCodeAndMetadataStatistics', 'webapp: memory code_sample=%u', 'code_and_metadata_size()', 'bytecode_and_metadata_size()', 'external_script_source_size()')) {
    if (!$patch.Contains($fragment)) { throw "Missing engine diagnostic: $fragment" }
}
foreach ($fragment in @('webapp: memory code_sample=%u v8_code=%llu v8_bytecode=%llu v8_script_source=%llu%c', '== 4 && sample < 4', 'engine_code_memory sample=%u')) {
    if (!$hostSource.Contains($fragment)) { throw "Missing host diagnostic validation: $fragment" }
}
Write-Output 'PASS: V8 code statistics and bounded host diagnostic contract.'
