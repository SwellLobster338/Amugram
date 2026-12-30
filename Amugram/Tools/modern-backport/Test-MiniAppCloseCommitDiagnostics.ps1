$ErrorActionPreference = 'Stop'
$source = Get-Content (Join-Path $PSScriptRoot '../../Amugram.Native.Venetium/MiniHost.cpp') -Raw
$start = $source.IndexOf('void TraceCloseCommit(')
$end = $source.IndexOf('void StartPostCloseMemorySnapshots()', $start)
if ($start -lt 0 -or $end -le $start) { throw 'Close commit diagnostics missing.' }
$helper = $source.Substring($start, $end - $start)
foreach ($token in @('GetAppMemoryReport()', 'AppMemoryUsage()', 'AppMemoryUsageLimit()',
    'PrivateCommitUsage()', 'TotalCommitUsage()', 'PeakPrivateCommitUsage()', 'close_commit stage=')) {
    if (!$helper.Contains($token)) { throw "Missing close commit field: $token" }
}
if (!$source.Contains('TraceCloseCommit("close_begin")') -or
    !$source.Contains('TraceCloseCommit("root_tab_closed")') -or
    !$source.Contains('TraceCloseCommit("post_close", elapsed)')) {
    throw 'Close, asynchronous tab destruction and post-close samples must be distinguished.'
}
$guard = $source.LastIndexOf('#if defined(AMUGRAM_NATIVE_DIAGNOSTICS)', $start)
if ($guard -lt 0 -or $source.IndexOf('#endif', $guard) -lt $start) {
    throw 'Close commit helper must be diagnostic-only.'
}
Write-Output 'PASS: close commit diagnostics distinguish close boundaries and process accounting.'
