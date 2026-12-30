$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../../Amugram/Controls'
foreach ($file in @('LottieView.cs', 'AnimationView.cs')) {
    $source = Get-Content -Raw (Join-Path $root $file)
    foreach ($fragment in @('Type _lastRenderErrorType', '_lastRenderErrorType != errorType', '_lastRenderErrorType = errorType', '_lastRenderErrorType = null')) {
        if (-not $source.Contains($fragment)) { throw "$file is missing $fragment" }
    }
}
$animation = Get-Content -Raw (Join-Path $root 'AnimationView.cs')
foreach ($fragment in @('if (emptyFrames == 1)', 'if (emptyFrames == 3)', 'WEBM:NO_FRAMES')) {
    if (-not $animation.Contains($fragment)) { throw "Missing empty-frame handling: $fragment" }
}
foreach ($fragment in @('StoryMetricsEnabled', 'StoryMetricWindowLimit', '++_storyMetricWindows >= StoryMetricWindowLimit', 'Volatile.Write(ref _storyMetricsComplete, 1)', 'Volatile.Write(ref _storyMetricsComplete, 0)')) {
    if (-not $animation.Contains($fragment)) { throw "Missing bounded story diagnostics: $fragment" }
}
Write-Output 'Media render diagnostic checks passed.'
