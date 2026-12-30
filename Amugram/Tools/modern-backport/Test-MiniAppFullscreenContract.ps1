$ErrorActionPreference = 'Stop'
$page = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Views/MiniAppPage.cs') -Raw

foreach ($token in @(
    'web_app_request_fullscreen',
    'web_app_exit_fullscreen',
    'EnterMiniAppFullscreen();',
    'ExitMiniAppFullscreen();',
    'ApplicationView.GetForCurrentView()',
    'view.TryEnterFullScreenMode() && view.IsFullScreenMode',
    'view.ExitFullScreenMode();',
    '_miniAppEnteredFullscreen = true;',
    'if (!_miniAppEnteredFullscreen) return;',
    'fullscreen_changed", "{\"is_fullscreen\":true,\"blur_enabled\":false}"',
    'fullscreen_changed", "{\"is_fullscreen\":false}"',
    'fullscreen_failed", "{\"error\":\"ALREADY_FULLSCREEN\"}"',
    'fullscreen_failed", "{\"error\":\"UNSUPPORTED\"}"',
    'RestoreMiniAppFullscreen();',
    'if (view.IsFullScreenMode)',
    'if (_miniAppEnteredFullscreen && view.IsFullScreenMode)'
)) {
    if (-not $page.Contains($token)) {
        throw "Missing Mini App fullscreen contract: $token"
    }
}

$requestStart = $page.IndexOf('private void EnterMiniAppFullscreen')
$requestEnd = $page.IndexOf('private void ExitMiniAppFullscreen', $requestStart)
$request = $page.Substring($requestStart, $requestEnd - $requestStart)
if ($request.IndexOf('fullscreen_changed') -lt 0 -or
    $request.IndexOf('view.TryEnterFullScreenMode() && view.IsFullScreenMode') -gt $request.IndexOf('fullscreen_changed')) {
    throw 'Fullscreen success event must follow a confirmed actual mode transition.'
}
if ($request.IndexOf('if (view.IsFullScreenMode)') -gt $request.IndexOf('TryEnterFullScreenMode')) {
    throw 'An already-fullscreen host mode must be preserved and reported as ALREADY_FULLSCREEN.'
}

$exitStart = $page.IndexOf('private void ExitMiniAppFullscreen')
$exitEnd = $page.IndexOf('private void RestoreMiniAppFullscreen', $exitStart)
$exit = $page.Substring($exitStart, $exitEnd - $exitStart)
$exitCall = $exit.IndexOf('view.ExitFullScreenMode();')
$confirmedExit = $exit.IndexOf('if (_miniAppEnteredFullscreen && view.IsFullScreenMode)', $exitCall)
$changedEvent = $exit.IndexOf('fullscreen_changed', $confirmedExit)
if ($exitCall -lt 0 -or $confirmedExit -lt $exitCall -or $changedEvent -lt $confirmedExit -or
    !$exit.Contains('fullscreen_failed')) {
    throw 'Explicit exit must preserve other fullscreen modes and report the resulting state.'
}

$restoreStart = $page.IndexOf('private void RestoreMiniAppFullscreen')
$restoreEnd = $page.IndexOf('protected override void OnNavigatedFrom', $restoreStart)
$restore = $page.Substring($restoreStart, $restoreEnd - $restoreStart)
if ($restore.IndexOf('if (!_miniAppEnteredFullscreen) return;') -lt 0) {
    throw 'Closing the Mini App must preserve any fullscreen mode it did not enter.'
}

Write-Output 'PASS: Mini App fullscreen request, exit, failure payloads and mode ownership.'
