$ErrorActionPreference = 'Stop'
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..\..')).Path
$source = [IO.File]::ReadAllText((Join-Path $repoRoot 'Amugram\Amugram\Controls\AnimationView.cs'))

function Extract-Method([string]$text, [string]$signature) {
    $start = $text.IndexOf($signature, [StringComparison]::Ordinal)
    if ($start -lt 0) { throw "Production method is missing: $signature" }
    $open = $text.IndexOf('{', $start)
    $depth = 0
    for ($i = $open; $i -lt $text.Length; $i++) {
        if ($text[$i] -eq '{') { $depth++ }
        elseif ($text[$i] -eq '}') {
            $depth--
            if ($depth -eq 0) { return $text.Substring($start, $i - $start + 1) }
        }
    }
    throw "Production method has unbalanced braces: $signature"
}

$invalidate = Extract-Method $source 'public void Invalidate()'
$record = Extract-Method $source 'private void RecordStoryRenderMetric(long renderStarted, long nativeRenderTicks, bool overlapSkipped)'
$format = Extract-Method $source 'private static string FormatStoryRenderMetrics(long attempts, long overlapSkips, long renderTicksTotal,'
$format = $format.Replace('private static string', 'public static string')
if (-not $invalidate.Contains('RecordStoryRenderMetric(renderStarted, 0, true)') -or
    -not $invalidate.Contains('var nativeRenderStarted = UseStoryPlaybackCadence ? Stopwatch.GetTimestamp() : 0;') -or
    -not $invalidate.Contains('RecordStoryRenderMetric(renderStarted, nativeRenderTicks, false)')) {
    throw 'Invalidate must count overlap skips and total/native render durations.'
}
if (-not $record.Contains('if (!UseStoryPlaybackCadence) return;') -or
    -not $record.Contains('Interlocked.Increment(ref _storyRenderAttempts)') -or
    -not $record.Contains('Interlocked.Add(ref _storyRenderTicksTotal, renderTicks)') -or
    -not $record.Contains('Interlocked.Add(ref _storyNativeRenderTicksTotal, nativeRenderTicks)')) {
    throw 'Story render aggregation must be gated and use low-overhead counters.'
}
if ($record.Contains('MediaTrace.Write')) { throw 'Per-attempt render aggregation must not emit per-frame logs.' }
if (-not $source.Contains('FormatStoryRenderMetrics(attempts, overlapSkips, renderTicksTotal, renderTicksMax,') -or
    -not $source.Contains('MediaTrace.Write("stories.viewer.fps", sample)')) {
    throw 'Render aggregates must be appended to the existing bounded FPS sample.'
}

$harness = @"
using System;
using System.Diagnostics;
using System.Globalization;
public static class StoryRenderMetricProbe {
    $format
}
"@
Add-Type -TypeDefinition $harness -CompilerOptions '/langversion:7.3' -ErrorAction Stop
$frequency = [Diagnostics.Stopwatch]::Frequency
$sample = [StoryRenderMetricProbe]::FormatStoryRenderMetrics(2, 1, [long]($frequency / 10), [long]($frequency * 8 / 100), [long]($frequency / 50), [long]($frequency * 15 / 1000))
foreach ($required in @('renderAttempts=2', 'renderOverlapSkips=1', 'renderTotalMs=100.00', 'renderMaxMs=80.00', 'nativeRenderTotalMs=20.00', 'nativeRenderMaxMs=15.00')) {
    if (-not $sample.Contains($required)) { throw "Formatted sample is missing $required`: $sample" }
}
$emptySample = [StoryRenderMetricProbe]::FormatStoryRenderMetrics(0, 0, 0, 0, 0, 0)
if (-not $emptySample.Contains('renderTotalMs=0.00') -or -not $emptySample.Contains('nativeRenderTotalMs=0.00')) {
    throw 'Empty render windows must format finite zero durations.'
}
Write-Output 'PASS: story render counters are gated, aggregated without per-frame logging, and formatted in the bounded metrics sample.'
