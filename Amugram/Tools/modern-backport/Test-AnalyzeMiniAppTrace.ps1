$ErrorActionPreference = 'Stop'
$analyzer = Join-Path $PSScriptRoot 'Analyze-MiniAppTrace.ps1'
$fixture = Join-Path $env:TEMP ('miniapp-trace-test-' + [Guid]::NewGuid().ToString('N') + '.txt')
try {
    @(
        '2026-12-23T00:00:00.5000000Z trace=miniapp.document.state.invalid checks=8192 body_children=0 scripts=4 module_scripts=1 styles=1 resources=3 root_present=false memory=77 thread=1 payload=DOM_SECRET unexpected=UNSAFE_TEXT url=https://secret.example/dom'
        '2026-12-23T00:00:00.3000000Z trace=miniapp.content_loading memory=77 thread=1'
        '2026-12-23T00:00:00.3000000Z trace=miniapp.navigation_completed.success memory=77 thread=1 url=https://secret.example/path?token=SECRET'
        '2026-12-23T00:00:00.4000000Z trace=miniapp.long_running_script elapsed_ms=1200 memory=77 thread=1'
        '2026-12-23T00:00:00.1000000Z trace=miniapp.navigation_completed.failed status=NotFound memory=77 thread=1 url=https://secret.example/fail'
        '2026-12-23T00:00:00.4500000Z trace=miniapp.dom_content_loaded memory=77 thread=1'
        '2026-12-23T00:00:00.6000000Z trace=miniapp.bridge.event type=web_app_ready payload=SECRET'
    ) | Set-Content -LiteralPath $fixture -Encoding UTF8
    $output = @(& $analyzer -Path $fixture | ForEach-Object { "$_" })
    $joined = $output -join "`n"
    foreach ($token in @('navigation_completed.failed status=NotFound', 'content_loading', 'navigation_completed.success', 'long_running_script elapsed_ms=1200', 'dom_content_loaded', 'document.state.invalid checks=8192 body_children=0 scripts=4 module_scripts=1 styles=1 resources=3 root_present=false', 'bridge.event type=web_app_ready')) {
        if (!$joined.Contains($token)) { throw "Analyzer omitted expected event: $token" }
    }
    if ($joined.IndexOf('navigation_completed.failed') -gt $joined.IndexOf('content_loading') -or
        $joined.IndexOf('content_loading') -gt $joined.IndexOf('navigation_completed.success') -or
        $joined.IndexOf('navigation_completed.success') -gt $joined.IndexOf('long_running_script') -or
        $joined.IndexOf('long_running_script') -gt $joined.IndexOf('dom_content_loaded') -or
        $joined.IndexOf('dom_content_loaded') -gt $joined.IndexOf('document.state.invalid') -or
        $joined.IndexOf('document.state.invalid') -gt $joined.IndexOf('bridge.event')) { throw 'Analyzer did not sort events chronologically.' }
    foreach ($secret in @('secret.example', 'SECRET', 'UNSAFE_TEXT', 'unexpected=', 'memory=', 'thread=')) {
        if ($joined.Contains($secret)) { throw "Analyzer leaked forbidden trace data: $secret" }
    }
    foreach ($status in @('navigation failed observed: yes', 'navigation success observed: yes', 'ContentLoading observed: yes', 'LongRunningScriptDetected observed: yes', 'DOMContentLoaded observed: yes', 'DOM diagnostic observed: yes', 'bridge event observed: yes')) {
        if (!$joined.Contains($status)) { throw "Analyzer summary omitted status: $status" }
    }
    Write-Output 'PASS: Mini App trace ordering, event summaries and privacy filtering.'
}
finally {
    Remove-Item -LiteralPath $fixture -Force -ErrorAction SilentlyContinue
}
