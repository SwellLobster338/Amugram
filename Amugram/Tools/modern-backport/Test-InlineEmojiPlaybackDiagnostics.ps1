$ErrorActionPreference = 'Stop'
$sourcePath = Join-Path $PSScriptRoot '../../Amugram/Controls/InlineEmojiPlayback.cs'
$source = [IO.File]::ReadAllText($sourcePath)

if ($source -notmatch '(?s)#if DEBUG \|\| AMUGRAM_DIAGNOSTICS\s+(?:(?!#endif).)*?private const int UpdateDurationSampleWindow = 20;(?:(?!#endif).)*?#endif') {
    throw 'Emoji playback duration counters must be diagnostic-only.'
}
if ($source -notmatch '(?s)private static void Update\(\)\s*\{\s+#if DEBUG \|\| AMUGRAM_DIAGNOSTICS\s+var updateStarted = System\.Diagnostics\.Stopwatch\.GetTimestamp\(\);\s+try\s+\{.*?finally\s*\{\s+RecordUpdateDuration\(System\.Diagnostics\.Stopwatch\.GetTimestamp\(\) - updateStarted\);\s+\}\s+#endif') {
    throw 'Update duration sampling must include all return paths and compile only for Debug/Diagnostics.'
}
foreach ($field in @('totalMs=', 'maxMs=', 'over16ms=', 'over50ms=')) {
    if (-not $source.Contains($field)) { throw "Missing aggregated emoji playback duration field $field" }
}
if ($source -notmatch '(?s)#if DEBUG \|\| AMUGRAM_DIAGNOSTICS\s+private static void RecordUpdateDuration\(long elapsedTicks\).*?MediaTrace\.Write\("emoji\.update\.duration"') {
    throw 'Aggregated duration records must be diagnostics-only and emitted through MediaTrace.'
}
if ($source -notmatch 'elapsedTicks > System\.Diagnostics\.Stopwatch\.Frequency \* 16 / 1000' -or
    $source -notmatch 'elapsedTicks > System\.Diagnostics\.Stopwatch\.Frequency \* 50 / 1000') {
    throw 'The scan must separately count work above 16 ms and 50 ms.'
}
if ($source -notmatch '(?s)#if DEBUG \|\| AMUGRAM_DIAGNOSTICS\s+_layoutUpdateCount\+\+;\s+#endif' -or
    $source -notmatch '(?s)#if DEBUG \|\| AMUGRAM_DIAGNOSTICS\s+_visibilityScanCount\+\+;\s+#endif') {
    throw 'Layout and visibility diagnostic counters must be absent in Release.'
}
if ($source -notmatch '(?s)#if DEBUG \|\| AMUGRAM_DIAGNOSTICS\s+// A visible animated row.*?LastTracePlaying != visible\).*?MediaTrace\.Write\("emoji\.chatList\.playback".*?#endif') {
    throw 'Chat-list playback diagnostics must record transitions only and compile out of Release.'
}

'PASS: emoji visibility scan duration totals, maxima, and >16ms/>50ms counts are sampled in 20-scan diagnostic windows; Release has no sampling wrapper.'
