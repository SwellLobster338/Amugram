$ErrorActionPreference = 'Stop'
$page = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Views/MiniAppPage.cs') -Raw
$call = $page.IndexOf('ProbeInlineModuleExecution();')
$state = $page.IndexOf('fields[24] == "no"')
$start = $page.IndexOf('private async void ProbeInlineModuleExecution')
$end = $page.IndexOf('private static bool IsSafeDiagnosticToken', $start)
if ($state -lt 0 -or $call -lt $state -or $start -lt 0 -or $end -lt $start) {
    throw 'Inline module probe must start only after the WebView reports noModule support absent.'
}
if (-not $page.Contains('private static bool _inlineModuleProbeStarted;') -or
    -not $page.Contains('moduleScriptCount > 0 && fields[24] == "no" && !_inlineModuleProbeStarted')) {
    throw 'The offline probe must run at most once per app process and only when a module script is present.'
}
$probe = $page.Substring($start, $end - $start)
foreach ($token in @(
    'new WebView { Width = 1, Height = 1, Opacity = 0, IsHitTestVisible = false }',
    'TaskCompletionSource<bool>',
    'NavigateToString("<!doctype html><html><head></head><body></body></html>")',
    "s.type='module'",
    'window.__amugramInlineModuleProbe=',
    "Task.Delay(300)",
    'marker=ran',
    'marker=not_run',
    'Task.Delay(5000)',
    'host.Children.Remove(probe)',
    'miniapp.module_probe'
)) {
    if (-not $probe.Contains($token)) { throw "Missing isolated inline-module probe contract: $token" }
}
foreach ($forbidden in @('fetch(', 'XMLHttpRequest(', 'https://', 'http://', '_web.InvokeScriptAsync')) {
    if ($probe.Contains($forbidden)) { throw "Inline-module probe must remain isolated from Mini App/network: $forbidden" }
}

Write-Output 'PASS: bounded offline inline-module probe uses a separate temporary WebView and is removed after checking the execution marker.'
