$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '../../..')).Path
$tab = Get-Content -Raw (Join-Path $PSScriptRoot 'overlay/venetium_w10m/browser/vw_tab.cc')
$hostCode = Get-Content -Raw (Join-Path $root 'Amugram.Native.Venetium/engine/EngineHost.cpp')
$trace = Get-Content -Raw (Join-Path $root 'Amugram.Native.Venetium/MiniHost.cpp')
foreach ($category in @('telegram_games','telegram_web','same','cross','unknown')) {
    if (!$hostCode.Contains("webapp: script reset origin=$category") -or
        !$trace.Contains("webapp_script_reset_$category")) { throw "Missing $category mapping" }
}
foreach ($fragment in @('info.net_error == net::ERR_CONNECTION_RESET', 'IsOfficialTelegramGamesSdk(info.original_url)', 'IsOfficialTelegramSdk(info.original_url)', 'resource.IsSameOriginWith(document)', 'NoteF("webapp: script reset origin=%s", category)')) {
    if (!$tab.Contains($fragment)) { throw "Missing $fragment" }
}
$manifest = Get-Content -Raw (Join-Path $PSScriptRoot 'manifest.json') | ConvertFrom-Json
$hash = (Get-FileHash (Join-Path $PSScriptRoot 'overlay/venetium_w10m/browser/vw_tab.cc')).Hash
if ($hash -ne $manifest.'venetium_w10m/browser/vw_tab.cc') { throw 'Overlay hash mismatch' }
Write-Output 'PASS: fixed script reset origin categories and overlay hash.'
