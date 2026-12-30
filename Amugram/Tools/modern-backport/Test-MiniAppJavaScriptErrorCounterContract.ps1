$ErrorActionPreference = 'Stop'
$page = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Views/MiniAppPage.cs') -Raw

foreach ($token in @(
    'InstallMiniAppErrorCounters(sender, _navigationGeneration, _origin, e.Uri);',
    'window.addEventListener(''error'',function(){if(d.errors<9999)d.errors++;},true);',
    'window.addEventListener(''unhandledrejection'',function(){if(d.rejections<9999)d.rejections++;});',
    'miniapp.js_errors.install=ok',
    'miniapp.js_errors.install=unavailable',
    'SampleMiniAppErrorCounters(sender, _navigationGeneration, _origin, e.Uri);',
    'await System.Threading.Tasks.Task.Delay(1200);',
    'miniapp.js_errors.sample errors=',
    'miniapp.js_errors.sample=unavailable',
    'errors > 9999',
    'rejections > 9999',
    'generation != _navigationGeneration',
    '!ReferenceEquals(expectedOrigin, _origin)',
    '!IsSameHttpsOrigin(sender?.Source, eventUri)',
    'miniapp.js_errors.',
    'exception.GetType().Name'
)) {
    if (-not $page.Contains($token)) {
        throw "Missing Mini App JavaScript error counter contract: $token"
    }
}

$contentLoading = $page.IndexOf('private void WebContentLoading')
$installCall = $page.IndexOf('InstallMiniAppErrorCounters(sender, _navigationGeneration, _origin, e.Uri);', $contentLoading)
$domLoaded = $page.IndexOf('private void DocumentContentLoaded')
$sampleCall = $page.IndexOf('SampleMiniAppErrorCounters(sender, _navigationGeneration, _origin, e.Uri);', $domLoaded)
if ($contentLoading -lt 0 -or $installCall -lt $contentLoading -or $domLoaded -lt 0 -or $sampleCall -lt $domLoaded) {
    throw 'Error handlers must install at ContentLoading and sample after DOMContentLoaded.'
}

$installStart = $page.IndexOf('private async void InstallMiniAppErrorCounters')
$installEnd = $page.IndexOf('private void LongRunningScriptDetected', $installStart)
$sampleStart = $page.IndexOf('private async void SampleMiniAppErrorCounters')
$sampleEnd = $page.IndexOf('private async void TraceDocumentState', $sampleStart)
$counterCode = $page.Substring($installStart, $installEnd - $installStart) +
    $page.Substring($sampleStart, $sampleEnd - $sampleStart)
if ([regex]::Matches($counterCode, 'IsCurrentDiagnosticNavigation\(').Count -lt 5) {
    throw 'Install and delayed sample need navigation guards before and after script evaluation.'
}
foreach ($forbidden in @('event.message', 'event.reason', 'exception.Message', '.stack', 'rejectionReason')) {
    if ($counterCode.Contains($forbidden)) {
        throw "Raw JavaScript error payload must not be logged or inspected: $forbidden"
    }
}

Write-Output 'PASS: Early JavaScript error counter installation, delayed bounded sampling, payload privacy and navigation guards.'
