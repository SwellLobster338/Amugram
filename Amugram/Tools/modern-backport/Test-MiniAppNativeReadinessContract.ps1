$ErrorActionPreference = 'Stop'
$root = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$text = [IO.File]::ReadAllText((Join-Path $root 'Amugram.Native.Venetium\MiniHost.cpp'))
$start = $text.IndexOf('events.tabState =')
$end = $text.IndexOf('events.engineStopped =', $start)
if ($start -lt 0 -or $end -le $start) { throw 'Missing native tab-state callback' }
$tab = $text.Substring($start, $end - $start)
foreach ($required in @('MatchesOrigin(url, current->origin)', 'MarkReady(current, loading ?', 'ready_secure_loading')) {
    if (!$tab.Contains($required)) { throw "Missing loaded-document readiness: $required" }
}
foreach ($required in @('MatchesOrigin(o, s->origin)', 'OnFirstFrame(', 'timeout_no_tab_state', 'timeout_origin_mismatch', 'timeout_loading', 'timeout_tls_state')) {
    if (!$text.Contains($required)) { throw "Missing lifecycle guard: $required" }
}
if ($tab.Contains('OnWeb')) { throw 'Loaded document must not depend on bridge events' }
$originStart = $text.IndexOf('std::wstring HttpsOrigin(')
$originEnd = $text.IndexOf('thread_local int failureStage', $originStart)
if ($originStart -lt 0 -or $originEnd -le $originStart) { throw 'Missing origin validation' }
$origin = $text.Substring($originStart, $originEnd - $originStart)
foreach ($required in @('L"https://"', 'find_first_of', 'authority.find', '":443"', '!actual.empty() && actual == origin')) {
    if (!$origin.Contains($required)) { throw "Missing origin comparison guard: $required" }
}
Write-Output 'Native Mini App readiness contract passed'

foreach ($required in @(
    'RememberInitialState(active,',
    'if (!loading) ConfirmDocument(current);',
    'ConfirmDocument(s);',
    'type == "viewport_changed"', 'type == "theme_changed"',
    'type == "activated"', 'type == "deactivated"',
    's->initialState.clear();', 's->documentConfirmed = true;'
)) {
    if (!$text.Contains($required)) { throw "Missing initial state replay guard: $required" }
}
$replayStart = $text.IndexOf('void ConfirmDocument(')
$replayEnd = $text.IndexOf('void OnWeb(', $replayStart)
if ($replayStart -lt 0 -or $replayEnd -le $replayStart) { throw 'Missing document confirmation' }
$replay = $text.Substring($replayStart, $replayEnd - $replayStart)
if (!$replay.Contains('s->initialState') -or !$replay.Contains('s->initialState.clear()')) { throw 'Missing bounded state replay' }
Write-Output 'Native Mini App initial state replay contract passed'
