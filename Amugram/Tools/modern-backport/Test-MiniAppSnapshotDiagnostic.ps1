$ErrorActionPreference = 'Stop'
$root = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$hostText = [IO.File]::ReadAllText((Join-Path $root 'Amugram.Native.Venetium\engine\EngineHost.cpp'))
$mini = [IO.File]::ReadAllText((Join-Path $root 'Amugram.Native.Venetium\MiniHost.cpp'))
$overlay = [IO.File]::ReadAllText((Join-Path $PSScriptRoot 'venetium-miniapp\overlay\venetium_w10m\renderer\vw_webapp_frame_observer.cc'))
$format = 'webapp: snapshot body=%d script=%d canvas=%d wasm=%d webgl=%d webgl2=%d telegram=%d gameproxy=%d'
if (!$overlay.Contains($format)) { throw 'Snapshot format changed upstream' }
foreach ($required in @('"webapp: snapshot"', '" body="', '" script="', '" canvas="', '" wasm="',
    '" webgl="', '" webgl2="', '" telegram="', '" gameproxy="',
    "*cursor != '0' && *cursor != '1'", "*cursor == '\0'", 'TraceMiniEngineSnapshot(flags)')) {
    if (!$hostText.Contains($required)) { throw "Missing snapshot validation: $required" }
}
foreach ($required in @('flags > 255', 'webapp_snapshot_00', 'lastEngineSnapshot.exchange', 'lastEngineSnapshot.store(-1)')) {
    if (!$mini.Contains($required)) { throw "Missing bounded snapshot output: $required" }
}
if ($hostText.Contains('TraceMiniEngineSnapshot(line)') -or $mini.Contains('TraceLifecycle(lineFromEngine)')) {
    throw 'Raw engine text must not be logged'
}
'PASS: snapshot format, boolean validation and bounded fixed-code output.'
