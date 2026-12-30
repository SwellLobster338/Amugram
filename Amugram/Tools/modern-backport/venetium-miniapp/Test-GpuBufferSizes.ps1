$ErrorActionPreference = 'Stop'
$manifest = Get-Content (Join-Path $PSScriptRoot 'manifest.json') -Raw | ConvertFrom-Json
$contracts = @{
    'gpu/command_buffer/client/cmd_buffer_helper.cc' = @('std::min(ring_buffer_size, 256u * 1024u)', 'ring_buffer_size_ = ring_buffer_size;')
    'gpu/command_buffer/client/implementation_base.cc' = @('std::min(limits.mapped_memory_chunk_size, 256u * 1024u)', 'set_chunk_size_multiple(limits.mapped_memory_chunk_size)')
}
foreach ($relative in $contracts.Keys) {
    $source = Join-Path (Join-Path $PSScriptRoot 'overlay') $relative
    if ((Get-FileHash $source -Algorithm SHA256).Hash -ne $manifest.PSObject.Properties[$relative].Value) { throw "Hash mismatch: $relative" }
    $code = Get-Content $source -Raw
    foreach ($token in @('#if defined(VENETIUM_W10M)') + $contracts[$relative]) {
        if (!$code.Contains($token)) { throw "Missing GPU buffer contract: $token" }
    }
}
Write-Output 'PASS: phone GPU command rings and upload chunks have bounded initial sizes.'