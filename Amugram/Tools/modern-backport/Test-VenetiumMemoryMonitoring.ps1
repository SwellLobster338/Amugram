$ErrorActionPreference = 'Stop'
$source = Get-Content -Raw (Join-Path $PSScriptRoot '../../Amugram.Native.Venetium/MiniHost.cpp')
$close = [regex]::Match($source, 'extern "C" void MiniClose\(void\* p\)\s*\{(?<body>.*?)\n\}', [System.Text.RegularExpressions.RegexOptions]::Singleline)
if (!$close.Success) { throw 'MiniClose implementation missing.' }
$body = $close.Groups['body'].Value
$steps = @(
    'StopMemorySampling(keep)',
    'active.reset()',
    'host.api().tab_close(s->tab)',
    'host.api().memory_pressure(3)',
    's->view->Stop()'
)
$previous = -1
foreach ($step in $steps) {
    $position = $body.IndexOf($step, [StringComparison]::Ordinal)
    if ($position -le $previous) { throw "MiniClose must release in order: $step" }
    $previous = $position
}
if ($source -notmatch 'if \(!enabled->load\(\)\) return;' -or
    $source -notmatch 'if \(auto current = weak.lock\(\); current && current == active\)') {
    throw 'Memory samples must stop when the Mini App session ends.'
}
Write-Output 'PASS: Mini App close cancels sampling, closes the tab, requests cleanup and detaches rendering.'
