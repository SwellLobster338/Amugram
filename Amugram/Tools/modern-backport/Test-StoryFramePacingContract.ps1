$ErrorActionPreference = 'Stop'
$source = Get-Content -Raw (Join-Path $PSScriptRoot '../../Amugram/Controls/AnimationView.cs')
foreach ($required in @(
    'if (!StoryMetricsEnabled) return;',
    'if (_storyLastDecodedTimestamp != 0)',
    'gap > Stopwatch.Frequency / 30',
    'decodeMaxGapMs=',
    'decodeGapsOver33ms=',
    'if (++_storyMetricWindows >= StoryMetricWindowLimit)'
)) {
    if (!$source.Contains($required)) { throw "Missing story pacing contract: $required" }
}
Write-Output 'PASS: bounded story-only decoded frame pacing metrics.'
