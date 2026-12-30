$ErrorActionPreference = 'Stop'
$overlay = Join-Path $PSScriptRoot 'overlay'
$tab = [IO.File]::ReadAllText((Join-Path $overlay 'venetium_w10m/browser/vw_tab.cc'))
$hostRoot = Join-Path $PSScriptRoot '../../../Amugram.Native.Venetium'
$engine = [IO.File]::ReadAllText((Join-Path $hostRoot 'engine/EngineHost.cpp'))
$trace = [IO.File]::ReadAllText((Join-Path $hostRoot 'MiniHost.cpp'))
$header = [IO.File]::ReadAllText((Join-Path $hostRoot 'MiniPresentationTrace.h'))
foreach ($needle in @('case Destination::kImage:', 'RequestDestination::kImage', 'resource category=image failure=subframe')) {
    if (!$tab.Contains($needle)) { throw "Missing image diagnostic: $needle" }
}
foreach ($kind in @('Network', 'Http', 'Subframe')) {
    if (!$header.Contains("ResourceImage$kind") -or !$engine.Contains("MiniEngineDiagnostic::ResourceImage$kind") -or !$trace.Contains("webapp_resource_image_$($kind.ToLowerInvariant())")) { throw "Missing image mapping: $kind" }
}
if (!$trace.Contains('uint64_t{1} << index')) { throw 'Diagnostic mask cannot represent all codes.' }
$manifest = Get-Content -Raw (Join-Path $PSScriptRoot 'manifest.json') | ConvertFrom-Json
$key = 'venetium_w10m/browser/vw_tab.cc'
if ((Get-FileHash (Join-Path $overlay $key) -Algorithm SHA256).Hash -ne $manifest.$key) { throw 'Overlay hash mismatch.' }
'PASS: image failure categories, host mappings and overlay hash.'
