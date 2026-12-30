param()
$ErrorActionPreference = 'Stop'
$root = Resolve-Path (Join-Path $PSScriptRoot '..\..')
$engineView = Get-Content -LiteralPath (Join-Path $root 'Amugram.Native.Venetium\client\EngineView.cpp') -Raw
$nativeSource = Get-Content -LiteralPath (Join-Path $root 'Amugram.Native.Venetium\MiniHost.cpp') -Raw
$page = Get-Content -LiteralPath (Join-Path $root 'Amugram\Views\MiniAppPage.cs') -Raw
$hostSource = Get-Content -LiteralPath (Join-Path $root 'Amugram.Native.Venetium\engine\EngineHost.cpp') -Raw
$stop = [regex]::Match($engineView, 'void EngineView::Stop\(\)\s*\{(?<body>.*?)\n\}', [System.Text.RegularExpressions.RegexOptions]::Singleline)
if (!$stop.Success) { throw 'EngineView::Stop implementation missing' }
foreach ($required in @('SetRendering(false)', 'roomTimer_.Stop()', 'whenRoom_ = nullptr')) {
    if (!$stop.Groups['body'].Value.Contains($required)) { throw "EngineView::Stop does not release $required" }
}
$renderStop = [regex]::Match($engineView, 'void EngineView::SetRendering\(bool visible\)\s*\{(?<body>.*?)\n\}', [System.Text.RegularExpressions.RegexOptions]::Singleline)
if (!$renderStop.Success -or !$renderStop.Groups['body'].Value.Contains('CompositionTarget::Rendering(tick_)')) {
    throw 'SetRendering(false) must unsubscribe the frame callback'
}
if ($stop.Groups['body'].Value.IndexOf('roomTimer_.Stop()') -lt 0 -or $stop.Groups['body'].Value -match 'if\s*\(\s*!tick_\s*\)\s*return') {
    throw 'Room timer cancellation must run even when rendering was never started'
}
foreach ($required in @('lifetime_.reset()', 'inputPane_.Showing(paneShowing_)', 'inputPane_.Hiding(paneHiding_)')) {
    if (!$stop.Groups['body'].Value.Contains($required)) { throw "EngineView::Stop does not release $required" }
}
if ($engineView -notmatch 'PostToUi\(\[this, life\]' -or $engineView -match '\[this\]') {
    throw 'View callbacks must guard access to the view lifetime'
}
foreach ($required in @('sharedPanel', 'set_panel(winrt::get_abi(sharedPanel))', 'EngineView>(scale, sharedPanel)')) {
    if (!$nativeSource.Contains($required)) { throw "Shared presentation panel contract missing $required" }
}
if ($nativeSource.Contains('--vw-present=bitmap')) { throw 'Mini Apps should allow the engine presentation guard to select a fallback' }
foreach ($required in @('IndexOf(panel_, index)', 'RemoveAt(index)')) {
    if (!$stop.Groups['body'].Value.Contains($required)) { throw "Panel must be detached on close: $required" }
}
if ($engineView -notmatch 'panel_\.Visibility\(Visibility::Visible\)[\s\S]*root_\.Children\(\)\.Append\(panel_\)' -or
    $stop.Groups['body'].Value -notmatch 'panel_\.Visibility\(Visibility::Collapsed\)[\s\S]*RemoveAt\(index\)') {
    throw 'Shared panel must become visible on attach and collapse before detaching its old surface'
}
$close = [regex]::Match($nativeSource, 'void MiniClose\(void\* p\)\s*\{(?<body>.*?)\n\}', [System.Text.RegularExpressions.RegexOptions]::Singleline)
foreach ($required in @('StopWatchdog(keep)', 'active.reset()', 'host.api().tab_close', 's->view->Stop()')) {
    if (!$close.Groups['body'].Value.Contains($required)) { throw "MiniClose does not release $required" }
}
if (!$page.Contains('_nativeView.Close()') -or !$page.Contains('OnNavigatedFrom')) { throw 'MiniAppPage does not close native host on navigation exit' }
if ($nativeSource -notmatch 'void Fail\([\s\S]*s->view->Stop\(\)[\s\S]*s->failure\(s->context\)') {
    throw 'Failed page must collapse the panel before managed failure teardown'
}
$resume = [regex]::Match($nativeSource, 'if\s*\(host\.started\(\)\)\s*\{(?<body>.*?)\n    \}', [System.Text.RegularExpressions.RegexOptions]::Singleline)
foreach ($required in @('s->view->Start()', 'tab_create', 'tab_navigate')) {
    if (!$resume.Groups['body'].Value.Contains($required)) { throw "Reopened view does not restore $required" }
}
# App suspension is controlled by the app lifecycle, independent of opening a tab.
$app = Get-Content (Join-Path $root 'Amugram/App.xaml.cs') -Raw
if ($nativeSource -notmatch 'MiniSetApplicationSuspended\(bool suspended\)[\s\S]*?app_state\(suspended \? 1 : 0\)' -or
    $app -notmatch 'OnResuming[\s\S]*?SetApplicationSuspended\(false\)' -or
    $app -notmatch 'OnSuspendingAsync[\s\S]*?SetApplicationSuspended\(true\)') {
    throw 'Application suspend and resume must reach the native engine.'
}
if (!$hostSource.Contains('::CloseHandle(host.thread_)')) { throw 'Finished engine thread handle is not released' }
Write-Output 'PASS: closing before first layout cancels deferred engine startup and rendering callbacks, watchdog, and tab.'
