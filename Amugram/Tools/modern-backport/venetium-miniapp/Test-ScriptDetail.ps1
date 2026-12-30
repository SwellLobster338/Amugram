$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '../../..')).Path
$cc = Get-Content -Raw (Join-Path $PSScriptRoot 'overlay/venetium_w10m/renderer/vw_webapp_frame_observer.cc')
$hostCode = Get-Content -Raw (Join-Path $root 'Amugram.Native.Venetium/engine/EngineHost.cpp')
foreach ($fragment in @('trusted->IsTrue()', 'script_detail_count_ < 8', 'script_detail_seen_[detail]', 'GetCurrentContext()', '"readyState"', '"async"', '"defer"', '"module"', 'resource.IsSameOriginWith(current)', 'webapp: script detail=%02X')) {
    if (!$cc.Contains($fragment)) { throw "Missing $fragment" }
}
if ($hostCode -notmatch 'hi \* 16 \+ lo < 80') { throw 'Missing detail bounds' }
$m = Get-Content -Raw (Join-Path $PSScriptRoot 'manifest.json') | ConvertFrom-Json
foreach ($file in @('vw_webapp_frame_observer.cc','vw_webapp_frame_observer.h')) {
    $key = "venetium_w10m/renderer/$file"
    if ((Get-FileHash (Join-Path $PSScriptRoot "overlay/$key")).Hash -ne $m.$key) { throw "Hash mismatch: $key" }
}
Write-Output 'PASS: bounded trusted script detail, fixed fields and overlay hashes.'
