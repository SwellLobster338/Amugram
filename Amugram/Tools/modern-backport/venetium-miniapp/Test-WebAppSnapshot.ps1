$ErrorActionPreference = 'Stop'
$overlay = Join-Path $PSScriptRoot 'overlay'
$relative = 'venetium_w10m/renderer/vw_webapp_frame_observer.cc'
$source = [IO.File]::ReadAllText((Join-Path $overlay $relative))
$start = $source.IndexOf('void VwWebAppFrameObserver::SnapshotCapabilities()')
$end = $source.IndexOf('bool VwWebAppFrameObserver::IsCurrentDocument()')
if ($start -lt 0 -or $end -le $start) { throw 'Snapshot missing' }
$snapshot = $source.Substring($start, $end - $start)
foreach ($required in @('IsCurrentDocument()', 'context_.IsEmpty()', 'QuerySelector', 'HasOwnProperty', '"WebAssembly"', '"WebGLRenderingContext"', '"WebGL2RenderingContext"')) {
    if (!$snapshot.Contains($required)) { throw "Missing $required" }
}
foreach ($forbidden in @('ExecuteScript', 'TextContent', 'GetAttribute', 'GetIdAttribute', 'Url()', 'getContext', 'Utf8Value', '->Call(')) {
    if ($snapshot.Contains($forbidden)) { throw "Unexpected snapshot access $forbidden" }
}
if ($snapshot -notmatch 'NoteF\("webapp: snapshot body=%d script=%d canvas=%d wasm=%d webgl=%d webgl2=%d telegram=%d gameproxy=%d",\s*body, script, canvas, wasm, webgl, webgl2, telegram, game_proxy\);') { throw 'Unexpected snapshot payload' }
if ([regex]::Matches($source, '&VwWebAppFrameObserver::SnapshotCapabilities').Count -ne 1 -or
    !$source.Contains('base::Seconds(15)') -or !$source.Contains('weak_factory_.InvalidateWeakPtrs()')) { throw 'Unexpected scheduling' }
$manifest = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'manifest.json') -Raw | ConvertFrom-Json
foreach ($file in @($relative, 'venetium_w10m/renderer/vw_webapp_frame_observer.h')) {
    if ((Get-FileHash -LiteralPath (Join-Path $overlay $file) -Algorithm SHA256).Hash -ne $manifest.$file) { throw "Hash mismatch: $file" }
}
Write-Output 'PASS: bounded read-only snapshot, scheduling and hashes.'