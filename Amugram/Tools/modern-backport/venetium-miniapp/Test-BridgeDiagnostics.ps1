$ErrorActionPreference = 'Stop'
$relative = 'venetium_w10m/renderer/vw_webapp_frame_observer.cc'
$sourcePath = Join-Path (Join-Path $PSScriptRoot 'overlay') $relative
$source = [IO.File]::ReadAllText($sourcePath)
foreach ($stage in @(
    'webapp: context ready proxy=%d wasm=%d',
    'webapp: first page event forwarded',
    'webapp: dispatch receiver=missing',
    'webapp: dispatch payload=invalid_json',
    'webapp: dispatch callback=failed',
    'webapp: dispatch callback=ok',
    'webapp: dispatch document=stale'
)) {
    if (!$source.Contains($stage)) { throw "Missing diagnostic stage: $stage" }
}
# Diagnostics must use fixed labels or explicitly bounded flags and categories.
$notes = [regex]::Matches($source, '\bNote(?:F)?\s*\([^;]*\);')
foreach ($note in $notes) {
    $text = $note.Value
    if ($text -match '^NoteF') {
        if ($text -notmatch '^NoteF\("webapp: context ready proxy=%d wasm=%d",\s*proxy_method_installed && proxy_installed, wasm_available\);$' -and
            $text -notmatch '^NoteF\("webapp: snapshot body=%d script=%d canvas=%d wasm=%d webgl=%d webgl2=%d telegram=%d gameproxy=%d",\s*body, script, canvas, wasm, webgl, webgl2, telegram, game_proxy\);$' -and
            $text -notmatch '^NoteF\("webapp: document snapshot=%02X", state \| \(scripts << 2\)\);$' -and
            $text -notmatch '^NoteF\("webapp: runtime kind=%s category=%s", kinds\[kind\], categories\[category\]\);$' -and
            $text -notmatch '^NoteF\("webapp: script detail=%02X", detail\);$' -and
            $text -notmatch '(?s)^NoteF\("webapp: memory v8_sample=%u v8_used=%llu v8_physical=%llu "\s*"v8_external=%llu v8_malloced=%llu",\s*phase, static_cast<unsigned long long>\(stats.used_heap_size\(\)\),\s*static_cast<unsigned long long>\(stats.total_physical_size\(\)\),\s*static_cast<unsigned long long>\(stats.external_memory\(\)\),\s*static_cast<unsigned long long>\(stats.malloced_memory\(\)\)\);$' -and
            $text -notmatch '(?s)^NoteF\("webapp: memory native_sample=%u oilpan_objects=%llu "\s*"oilpan_space=%llu discardable=%llu", phase,\s*static_cast<unsigned long long>\(cppgc::ProcessHeapStatistics::TotalAllocatedObjectSize\(\)\),\s*static_cast<unsigned long long>\(cppgc::ProcessHeapStatistics::TotalAllocatedSpace\(\)\),\s*static_cast<unsigned long long>\(discardable\)\);$') {
            throw 'Unexpected formatted diagnostic.'
        }
    } elseif ($text -notmatch '^Note\("webapp: [a-z _=]+"\);$') {
        throw 'Unexpected dynamic diagnostic.'
    }
}
foreach ($guard in @('noted_post_', 'noted_receiver_missing_', 'noted_dispatch_failed_', 'noted_dispatch_ok_', 'noted_invalid_json_', 'noted_stale_delivery_')) {
    if (!$source.Contains($guard)) { throw "Missing diagnostic bound: $guard" }
}
$manifest = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'manifest.json') -Raw | ConvertFrom-Json
foreach ($file in @($relative, 'venetium_w10m/renderer/vw_webapp_frame_observer.h')) {
    $actual = (Get-FileHash -LiteralPath (Join-Path (Join-Path $PSScriptRoot 'overlay') $file) -Algorithm SHA256).Hash
    if ($actual -ne $manifest.$file) { throw "Manifest hash mismatch: $file" }
}
Write-Output 'PASS: bounded fixed-stage diagnostics and overlay hashes validated.'
