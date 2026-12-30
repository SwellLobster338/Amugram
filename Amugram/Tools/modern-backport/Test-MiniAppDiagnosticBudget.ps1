$ErrorActionPreference = 'Stop'
$page = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Views/MiniAppPage.cs') -Raw
foreach ($token in @('Interlocked.Increment(ref _bridgeTraceCount) <= 32',
    'Interlocked.Increment(ref _viewportTraceCount) <= 8',
    'SendEvent("viewport_changed"')) {
    if (!$page.Contains($token)) { throw "Missing bounded diagnostics contract: $token" }
}
$start = $page.IndexOf('private void SendViewport(bool force')
$end = $page.IndexOf('private void AttachWindowVisibility', $start)
$viewport = $page.Substring($start, $end - $start)
if ($viewport -match '(?s)if \(System.Threading.Interlocked.Increment\(ref _viewportTraceCount\) <= 8\)\s*\{[^}]*SendEvent') {
    throw 'Diagnostic limits must not suppress viewport delivery.'
}
Write-Output 'PASS: Mini App diagnostics are bounded independently of event delivery.'