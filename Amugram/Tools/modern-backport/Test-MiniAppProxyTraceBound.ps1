$ErrorActionPreference = 'Stop'
$page = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Views/MiniAppPage.cs') -Raw

if (-not $page.Contains('private int _proxyCallbackEntryReported;')) {
    throw 'The first-callback diagnostic gate must be scoped to a MiniAppPage instance.'
}

if (-not [regex]::IsMatch($page, 'if \(System\.Threading\.Interlocked\.Exchange\(ref _proxyCallbackEntryReported, 1\) == 0\)\r?\n\s*Amugram\.Common\.StartupDiagnostics\.TraceImmediate\("miniapp\.proxy_callback\.enter"\)')) {
    throw 'The callback-entry breadcrumb must be emitted only by an atomic first-callback gate.'
}

if ([regex]::Matches($page, 'TraceImmediate\("miniapp\.proxy_callback\.enter"\)').Count -ne 1) {
    throw 'The proxy callback entry breadcrumb must have one bounded source site.'
}

foreach ($token in @(
    'TraceImmediate("miniapp.proxy_callback.dispatch")',
    'HandleBridgeEvent(message)',
    'generation == _navigationGeneration',
    'ReferenceEquals(expectedOrigin, _origin)'
)) {
    if (-not $page.Contains($token)) {
        throw "Per-event dispatch or stale-navigation guard is missing: $token"
    }
}

Write-Output 'PASS: proxy callback entry is traced once per MiniAppPage while per-event dispatch and generation/origin checks remain.'
