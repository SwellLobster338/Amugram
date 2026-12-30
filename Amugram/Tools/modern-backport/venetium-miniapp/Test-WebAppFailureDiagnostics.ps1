$ErrorActionPreference = 'Stop'
$overlay = Join-Path $PSScriptRoot 'overlay'
$tab = [IO.File]::ReadAllText((Join-Path $overlay 'venetium_w10m/browser/vw_tab.cc'))
$renderer = [IO.File]::ReadAllText((Join-Path $overlay 'venetium_w10m/renderer/vw_webapp_frame_observer.cc'))
foreach ($required in @('OnDidAddMessageToConsole', 'ResourceLoadComplete', 'diagnostic_console_mask_', 'diagnostic_resource_mask_', 'message.substr(0, 256)', 'ConsoleMessageLevel::kError', 'request_destination')) {
    if (!$tab.Contains($required)) { throw "Missing $required" }
}
$notes = [regex]::Matches($tab, 'NoteF\("webapp: (?:console|resource)[^;]+;')
if ($notes.Count -ne 2) { throw 'Unexpected diagnostic count' }
foreach ($note in $notes) {
    if ($note.Value -notmatch '^NoteF\("webapp: (?:console category=%s|resource category=%s failure=%s)",\s*label(?:,\s*network_error \? "network" : "http")?\);$') { throw 'Unexpected diagnostic payload' }
}
foreach ($label in @('other','wasm','syntax','reference','type','security','load','main','script','style','fetch')) {
    if (!$tab.Contains('"' + $label + '"')) { throw "Missing category $label" }
}
$primary = $renderer.IndexOf('"Telegram"')
$fallback = $renderer.IndexOf('"TelegramGameProxy"')
$call = $renderer.IndexOf('->Call(context, receiver, 2, args)')
if ($primary -lt 0 -or $fallback -le $primary -or $call -le $fallback) { throw 'Receiver priority invalid' }
$manifest = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'manifest.json') -Raw | ConvertFrom-Json
foreach ($file in @('venetium_w10m/browser/vw_tab.cc','venetium_w10m/browser/vw_tab.h','venetium_w10m/renderer/vw_webapp_frame_observer.cc')) {
    if ((Get-FileHash -LiteralPath (Join-Path $overlay $file) -Algorithm SHA256).Hash -ne $manifest.$file) { throw "Hash mismatch: $file" }
}
Write-Output 'PASS: fixed diagnostic categories, bounds, receiver priority and manifest hashes.'