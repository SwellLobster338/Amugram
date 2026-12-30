$ErrorActionPreference = 'Stop'
$page = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Views/MiniAppPage.cs') -Raw
$start = $page.IndexOf('private async void HandleBridgeEvent(string message)')
$worker = $page.IndexOf('private async System.Threading.Tasks.Task HandleBridgeEventAsync(string message)')
if ($start -lt 0 -or $worker -le $start) { throw 'Missing bridge task boundary.' }
$boundary = $page.Substring($start, $worker - $start)
foreach ($token in @('try { await HandleBridgeEventAsync(message); }', 'catch (Exception error)', 'miniapp.bridge.failed')) {
    if (!$boundary.Contains($token)) { throw "Missing exception boundary contract: $token" }
}
foreach ($token in @('generation != _navigationGeneration || !ReferenceEquals(origin, _origin)',
    'json.Length > 65536', 'miniapp.native.event.failed', 'miniapp.bridge.send.failed')) {
    if (!$page.Contains($token)) { throw "Missing bridge safety contract: $token" }
}
$sendStart = $page.IndexOf('private async void SendEvent(string name, string json)')
$sendEnd = $page.IndexOf('private void NavigationStarting', $sendStart)
$send = $page.Substring($sendStart, $sendEnd - $sendStart)
if ($send.IndexOf('try') -gt $send.IndexOf('_nativeView.SendEvent') -or !$send.Contains('catch (Exception error)')) {
    throw 'Native bridge sends must be covered by the exception boundary.'
}
Write-Output 'PASS: Mini App bridge observes async failures and protects native callbacks and sends.'

# The engine thread must never race a WinRT dispatcher assignment on reopen.
$native = Get-Content (Join-Path $PSScriptRoot '../../Amugram.Native.Venetium/MiniHost.cpp') -Raw
$engine = Get-Content (Join-Path $PSScriptRoot '../../Amugram.Native.Venetium/engine/EngineHost.cpp') -Raw
$hostHeader = Get-Content (Join-Path $PSScriptRoot '../../Amugram.Native.Venetium/engine/EngineHost.h') -Raw
if ($native.Contains('uiDispatcher') -or !$native.Contains('EngineHost::Get().PostToUi(') -or
    !$hostHeader.Contains('void PostToUi(') -or !$engine.Contains('dispatcher_ = dispatcher;')) {
    throw 'Native bridge must use the engine-owned UI dispatcher.'
}
