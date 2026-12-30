$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$hostSource = Get-Content (Join-Path $root 'Amugram.Native.Venetium/MiniHost.cpp') -Raw
$engineSource = Get-Content (Join-Path $root 'Amugram.Native.Venetium/engine/EngineHost.cpp') -Raw
$header = Get-Content (Join-Path $root 'Amugram.Native.Venetium/MiniPresentationTrace.h') -Raw

foreach ($required in @(
    'MiniAppTrace.txt', 'detailRecords.fetch_add(1)', 'detailDropped.fetch_add(1)',
    'detailRateWindowStart[repeatIndex]', 'now - windowStart >= 1000',
    'RateLimited',
    'bytes.QuadPart >= 262144', 'FlushFileBuffers(file)',
    'GetSystemTime(&utc)', 'GetTickCount64()', 'elapsed_ms=', 'duration_ms=',
    'hresult=0x%08X', 'usage=%llu limit=%llu dropped=%u',
    'TraceMiniAppDetail(MiniDetailEvent::Guard',
    'TraceMiniAppDetail(MiniDetailEvent::Failure',
    'TraceMiniAppDetail(MiniDetailEvent::Close',
    'TraceMiniAppDetail(MiniDetailEvent::EngineDiagnostic',
    'TraceMiniAppDetail(MiniDetailEvent::ScriptDiagnostic',
    'TraceMiniAppDetail(MiniDetailEvent::ConnectionDiagnostic',
    'TraceMiniAppDetail(MiniDetailEvent::RuntimeDiagnostic',
    'TraceMiniAppDetail(MiniDetailEvent::EngineLifecycle'
)) {
    if (!$hostSource.Contains($required)) { throw "Missing bounded detailed trace contract: $required" }
}
foreach ($required in @(
    'webapp: subframe detail stage=%15s net=%d http=%u origin=%15s%c',
    'TraceMiniSubframeDetail(stageCode, net, http, originCode)',
    'net >= -1000 && net <= 0',
    'http >= 100 && http <= 599'
)) {
    if (!$engineSource.Contains($required)) { throw "Missing bounded subframe whitelist: $required" }
}
foreach ($required in @(
    '"subframe_detail"',
    'stage * 3 + origin',
    'static_cast<unsigned>(-net) * 1000 + http',
    'engine_subframe_detail stage=%u net=%d http=%u origin=%u',
    'MiniDetailEvent::ViewStop, 1',
    'MiniDetailEvent::ViewStop, 4'
)) {
    if (!$hostSource.Contains($required)) { throw "Missing sanitized detail or teardown trace: $required" }
}
if (!$header.Contains('TraceMiniEngineLifecycle(unsigned stage, unsigned flags)')) {
    throw 'Missing fixed lifecycle interface.'
}
foreach ($required in @(
    'webapp: lifecycle stage=nav_start',
    'webapp: lifecycle stage=nav_redirect',
    'webapp: lifecycle stage=nav_ready authorized=%u',
    'webapp: lifecycle stage=nav_finish committed=%u error=%u authorized=%u',
    'webapp: lifecycle stage=context_release',
    'std::strcmp(line, expected) == 0',
    'TraceMiniEngineLifecycle(3, committed | (error << 1) | (authorized << 2))'
)) {
    if (!$engineSource.Contains($required)) { throw "Missing exact lifecycle whitelist: $required" }
}
if ($hostSource.Contains('TraceMiniAppDetail(MiniDetailEvent::EngineMemory, line)') -or
    $engineSource.Contains('TraceMiniEngineLifecycle(line)')) {
    throw 'Raw engine text must not enter the detailed trace.'
}
if ($hostSource.Contains('record >= 256')) {
    throw 'A session-wide event cap can hide a later Mini App failure.'
}
Write-Output 'PASS: Mini App trace has fixed categories, bounded records, UTC timing and sanitized lifecycle input.'
