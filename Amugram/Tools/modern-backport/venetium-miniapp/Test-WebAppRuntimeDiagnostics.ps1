$ErrorActionPreference = 'Stop'
$overlay = Join-Path $PSScriptRoot 'overlay'
$root = (Resolve-Path (Join-Path $PSScriptRoot '../../..')).Path
$relative = 'venetium_w10m/renderer/vw_webapp_frame_observer'
$source = [IO.File]::ReadAllText((Join-Path $overlay ($relative + '.cc')))
$header = [IO.File]::ReadAllText((Join-Path $overlay ($relative + '.h')))
$engine = [IO.File]::ReadAllText((Join-Path $root 'Amugram.Native.Venetium/engine/EngineHost.cpp'))
$hostSource = [IO.File]::ReadAllText((Join-Path $root 'Amugram.Native.Venetium/MiniHost.cpp'))
foreach ($guard in @('InstallDiagnostics(context)','DetachDiagnostics()','SetInternalFieldCount(1)','SetAlignedPointerInInternalField','GetAlignedPointerFromInternalField','self->IsCurrentDocument()','self->context_.Get(isolate) != context','"isTrusted"','"unhandledrejection"','"error"','"tagName"','"SCRIPT"','runtime_diagnostic_mask_ & bit','Length() <= 256','NoteF("webapp: runtime kind=%s category=%s", kinds[kind], categories[category])')) {
    if (!$source.Contains($guard)) { throw "Missing runtime guard $guard" }
}
foreach ($guard in @('diagnostic_listener_data_','runtime_diagnostic_mask_')) {
    if (!$header.Contains($guard)) { throw "Missing listener state $guard" }
}
foreach ($guard in @('"readyState"','"loading"','"interactive"','"complete"','script[src]','script:not([src])','script[type=module]','script[type=importmap]','NoteF("webapp: document snapshot=%02X"')) {
    if (!$source.Contains($guard)) { throw "Missing snapshot guard $guard" }
}
foreach ($kind in @('error','rejection','script')) {
    foreach ($category in @('wasm','syntax','reference','type','security','other')) {
        if ($kind -eq 'script' -and $category -ne 'other') { continue }
        if (!$engine.Contains('"webapp: runtime kind=' + $kind + ' category=' + $category + '"')) { throw 'Missing exact runtime mapping' }
        if (!$hostSource.Contains('"webapp_runtime_' + $kind + '_' + $category + '\r\n"')) { throw 'Missing fixed runtime trace' }
    }
}
foreach ($guard in @('p[2]','hi > 3','std::strcmp(line, entry.text) == 0')) {
    if (!$engine.Contains($guard)) { throw 'Missing strict parser guard' }
}
$manifest = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'manifest.json') -Raw | ConvertFrom-Json
foreach ($file in @(($relative + '.cc'),($relative + '.h'))) {
    if ((Get-FileHash -LiteralPath (Join-Path $overlay $file) -Algorithm SHA256).Hash -ne $manifest.$file) { throw "Hash mismatch: $file" }
}
Write-Output 'PASS: document-scoped runtime listeners, fixed categories and DOM snapshot.'
