$ErrorActionPreference = 'Stop'
$root = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$hostText = [IO.File]::ReadAllText((Join-Path $root 'Amugram.Native.Venetium\engine\EngineHost.cpp'))
$mini = [IO.File]::ReadAllText((Join-Path $root 'Amugram.Native.Venetium\MiniHost.cpp'))
$header = [IO.File]::ReadAllText((Join-Path $root 'Amugram.Native.Venetium\MiniPresentationTrace.h'))
foreach ($s in @('api_.set_logger(&OnEngineDiagnostic)', 'std::strncmp(line, "webapp: ", 8)', 'std::strcmp(line, entry.text) == 0', 'TraceMiniEngineDiagnostic(entry.code)')) {
    if (!$hostText.Contains($s)) { throw "Missing logger boundary: $s" }
}
foreach ($proxy in 0,1) { foreach ($wasm in 0,1) {
    $s = "webapp: context ready proxy=$proxy wasm=$wasm"
    if (!$hostText.Contains('"' + $s + '"')) { throw 'Missing context diagnostic' }
    if (!$mini.Contains("webapp_context_proxy${proxy}_wasm${wasm}")) { throw 'Missing fixed context output' }
}}
foreach ($s in @('webapp: first page event forwarded', 'webapp: dispatch receiver=missing',
    'webapp: dispatch payload=invalid_json', 'webapp: dispatch callback=failed',
    'webapp: dispatch callback=ok', 'webapp: dispatch document=stale')) {
    if (!$hostText.Contains('"' + $s + '"')) { throw "Missing fixed diagnostic: $s" }
}
if ($hostText.Contains('TraceMiniEngineDiagnostic(line)') -or $mini.Contains('TraceLifecycle(lineFromEngine)')) {
    throw 'Raw engine logging is forbidden'
}
foreach ($s in @('engineDiagnosticMask.fetch_or', 'index >= sizeof(lines)', 'std::lock_guard<std::mutex>')) {
    if (!$mini.Contains($s)) { throw "Missing bounded trace guard: $s" }
}
if (!$header.Contains('enum class MiniEngineDiagnostic')) { throw 'Missing fixed diagnostic type' }
Write-Output 'Mini App engine diagnostic contract passed'

# Every incoming category maps to a fixed enum and fixed output. Unknown
# categories and suffixes must not pass the exact-match boundary.
foreach ($category in @('wasm','syntax','reference','type','security','load','other')) {
    if (!$hostText.Contains('"webapp: console category=' + $category + '"') -or
        !$mini.Contains('webapp_console_' + $category + '\r\n')) {
        throw 'Missing fixed console category'
    }
}
foreach ($category in @('main','script','style','fetch','other')) {
    foreach ($failure in @('network','http')) {
        if (!$hostText.Contains('"webapp: resource category=' + $category + ' failure=' + $failure + '"') -or
            !$mini.Contains('webapp_resource_' + $category + '_' + $failure + '\r\n')) {
            throw 'Missing fixed resource category'
        }
    }
}
Write-Output 'Mini App console and resource diagnostic contract passed'


# Compositor pool samples have a fixed numeric format and never forward raw text.
foreach ($s in @('webapp: memory cc_sample=', ' cc_total=', 'if (++digits > 10) return;',
    'total > (0xffffffffULL - digit) / 10', 'if (*cursor) return;', 'engine_cc_memory sample=%u total=%llu')) {
    if (!$hostText.Contains($s)) { throw "Missing compositor parser guard: $s" }
}
$engineRoot = Join-Path $PSScriptRoot 'venetium-miniapp/overlay/venetium_w10m'
$tabText = [IO.File]::ReadAllText((Join-Path $engineRoot 'browser/vw_tab.cc'))
if (!$tabText.Contains('webapp: memory cc_sample=%u cc_total=%llu') -or
    !$tabText.Contains('cc::GetTrackedResourcePoolBytes()')) {
    throw 'Missing compositor sample producer'
}
Write-Output 'Mini App compositor memory diagnostic contract passed'


foreach ($s in @('webapp: sdk net=-', 'if (++digits > 3) return;',
    'if (!digits || !error || *cursor) return;', 'engine_sdk_net error=-%u')) {
    if (!$hostText.Contains($s)) { throw "Missing SDK error parser guard: $s" }
}
if (!$tabText.Contains('webapp: sdk net=%d') -or !$tabText.Contains('sdk && info.net_error < 0')) {
    throw 'Missing SDK error correlation'
}
Write-Output 'Mini App SDK error correlation contract passed'
