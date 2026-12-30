$ErrorActionPreference = 'Stop'
$overlay = Join-Path $PSScriptRoot 'overlay'
$tab = [IO.File]::ReadAllText((Join-Path $overlay 'venetium_w10m/browser/vw_tab.cc'))
$header = [IO.File]::ReadAllText((Join-Path $overlay 'venetium_w10m/browser/vw_tab.h'))
$root = (Resolve-Path (Join-Path $PSScriptRoot '../../..')).Path
$engine = [IO.File]::ReadAllText((Join-Path $root 'Amugram.Native.Venetium/engine/EngineHost.cpp'))
$hostSource = [IO.File]::ReadAllText((Join-Path $root 'Amugram.Native.Venetium/MiniHost.cpp'))
$trace = [IO.File]::ReadAllText((Join-Path $root 'Amugram.Native.Venetium/MiniPresentationTrace.h'))
foreach ($guard in @('url.SchemeIs("https")','!url.has_username()','!url.has_password()','!url.has_port()','url.host() == "telegram.org"','url.path() == "/js/games.js"','!url.has_query()','!url.has_ref()','IsOfficialTelegramGamesSdk(info.original_url)','resource_origin.IsSameOriginWith(document_origin)','resource_origin.opaque()','document_origin.opaque()','diagnostic_connection_mask_','diagnostic_games_sdk_')) {
    if (!$tab.Contains($guard)) { throw "Missing guard $guard" }
}
foreach ($name in @('diagnostic_connection_mask_','diagnostic_games_sdk_')) {
    if (!$header.Contains($name)) { throw "Missing state $name" }
}
$categories = @('closed','reset','refused','aborted','failed','address_invalid','address_unreachable')
$relations = @('same','cross','unknown')
for ($i = 0; $i -lt $categories.Count; $i++) {
    $category = $categories[$i]
    if (!$tab.Contains('return "' + $category + '"')) { throw "Missing classifier $category" }
    for ($j = 0; $j -lt $relations.Count; $j++) {
        $relation = $relations[$j]
        $entry = '{"webapp: connection failure=' + $category + ' origin=' + $relation + '", ' + $i + ', ' + $j + '}'
        if (!$engine.Contains($entry)) { throw "Missing exact mapping $category $relation" }
        if (!$hostSource.Contains('"webapp_connection_' + $category + '_' + $relation + '\r\n"')) { throw 'Missing fixed trace' }
    }
}
foreach ($pair in @(@($engine,'MiniEngineDiagnostic::GamesSdkFailed'), @($trace,'GamesSdkFailed'), @($hostSource,'webapp_games_sdk_failed'))) {
    if (!$pair[0].Contains($pair[1])) { throw 'Missing games SDK trace' }
}
if ($tab -notmatch 'NoteF\("webapp: connection failure=%s origin=%s", connection, relations\[relation\]\);') { throw 'Unexpected connection payload' }
$manifest = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'manifest.json') -Raw | ConvertFrom-Json
foreach ($file in @('venetium_w10m/browser/vw_tab.cc','venetium_w10m/browser/vw_tab.h')) {
    if ((Get-FileHash -LiteralPath (Join-Path $overlay $file) -Algorithm SHA256).Hash -ne $manifest.$file) { throw "Hash mismatch: $file" }
}
Write-Output 'PASS: bounded connection and official games SDK diagnostics.'
