$ErrorActionPreference = 'Stop'

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..\..')).Path
$source = [IO.File]::ReadAllText((Join-Path $repoRoot 'Amugram\Amugram\Controls\AnimationView.cs'))

function Extract-Method([string]$text, [string]$signature) {
    $start = $text.IndexOf($signature, [StringComparison]::Ordinal)
    if ($start -lt 0) { throw "Production method is missing: $signature" }
    $open = $text.IndexOf('{', $start)
    $depth = 1
    $index = $open + 1
    while ($index -lt $text.Length -and $depth -gt 0) {
        if ($text[$index] -eq '{') { $depth++ }
        elseif ($text[$index] -eq '}') { $depth-- }
        $index++
    }
    if ($depth -ne 0) { throw "Production method has unbalanced braces: $signature" }
    $text.Substring($start, $index - $start)
}

$draw = Extract-Method $source 'private void OnDraw(CanvasControl sender, CanvasDrawEventArgs args)'
$invalidate = Extract-Method $source 'public void Invalidate()'
$load = Extract-Method $source 'private Task LoadAnimationAsync(string source, ICanvasResourceCreator device)'
$record = Extract-Method $source 'private void RecordStoryFrameMetric(bool decodedFrame)'
$reset = Extract-Method $source 'private void ResetStoryFrameMetrics()'

if (-not $draw.Contains('args.DrawingSession.DrawImage(_bitmap')) { throw 'Canvas draw path changed unexpectedly.' }
if (-not $draw.Contains('RecordStoryFrameMetric(false)')) { throw 'Rendered Story frames are not counted at Canvas draw.' }
if (-not $invalidate.Contains('if (rendered > 0)') -or -not $invalidate.Contains('RecordStoryFrameMetric(true)')) {
    throw 'Only successfully decoded native frames should increment the decoded frame counter.'
}
if (-not $invalidate.Contains('RecordStoryFrameMetric(true)')) { throw 'Managed decoded frames are not counted.' }
if (-not $load.Contains('var storyLoadTimer = UseStoryPlaybackCadence ? Stopwatch.StartNew() : null;') -or
    -not $load.Contains('"state=opened,loadMs=" + storyLoadTimer.ElapsedMilliseconds')) {
    throw 'Only Story decoder loads must report elapsed open time alongside the existing throughput counters.'
}
if ($load.Contains('RecordStoryFrameMetric')) { throw 'Story open timing must not add work to the per-frame path.' }
foreach ($required in @('if (!UseStoryPlaybackCadence) return;', 'Stopwatch.GetTimestamp()', 'Stopwatch.Frequency', 'decodeFps=', 'canvasDrawFps=', 'MediaTrace.Write("stories.viewer.fps"')) {
    if (-not $record.Contains($required)) { throw "Frame metric implementation is missing: $required" }
}
if (-not $reset.Contains('_storyFrameMetricsWindowStart = 0;') -or -not $reset.Contains('_storyDecodedFrameCount = 0;') -or -not $reset.Contains('_storyCanvasDrawCount = 0;')) {
    throw 'Story source changes must reset metric windows.'
}
if ($record.Contains('MediaTrace.Write') -and -not $record.Contains('if (sample != null)')) {
    throw 'Metrics should be written in bounded windows rather than once per frame.'
}

'PASS: Stories trace decoded-frame and Canvas-draw rates in one-second windows; non-Story animations remain uninstrumented and no per-frame trace writes are added.'
