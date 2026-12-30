$ErrorActionPreference = 'Stop'

$sourcePath = Join-Path $PSScriptRoot '../../Amugram/Controls/AnimationView.cs'
$source = [IO.File]::ReadAllText((Resolve-Path $sourcePath))

function Extract-Block([string]$text, [string]$signature) {
    $start = $text.IndexOf($signature, [StringComparison]::Ordinal)
    if ($start -lt 0) { throw "Production block is missing: $signature" }
    $open = $text.IndexOf('{', $start)
    if ($open -lt 0) { throw "Opening brace is missing: $signature" }
    $depth = 0
    for ($index = $open; $index -lt $text.Length; $index++) {
        if ($text[$index] -eq '{') { $depth++ }
        elseif ($text[$index] -eq '}') {
            $depth--
            if ($depth -eq 0) { return $text.Substring($start, $index - $start + 1) }
        }
    }
    throw "Unbalanced production block: $signature"
}

$load = Extract-Block $source 'private Task LoadAnimationAsync(string source, ICanvasResourceCreator device)'
$nullLoad = Extract-Block $load 'if (animation == null)'
if (-not $nullLoad.Contains('_lastDiagnostic = "WEBM:NATIVE_LOAD_NULL";')) {
    throw 'The existing generic native-null diagnostic must remain unchanged.'
}
if (-not $nullLoad.Contains('FfmpegDecoderDiagnostics.ProbeHevcDecoder()')) {
    throw 'The null-load path must probe HEVC support through the managed diagnostic helper.'
}
if (-not $nullLoad.Contains('loadStage=unavailable-in-reused-winmd')) {
    throw 'The trace must state that native stage/error accessors are unavailable in the reused WinMD.'
}
if (-not $nullLoad.Contains('",hevc=" + hevcStatus')) {
    throw 'The trace must include the HEVC decoder probe result.'
}
if (-not $nullLoad.Contains('return;')) {
    throw 'A null native decoder must retain the existing failed-load return behavior.'
}

$beforeNull = $load.Substring(0, $load.IndexOf('if (animation == null)', [StringComparison]::Ordinal))
if ($beforeNull.Contains('ProbeHevcDecoder()')) {
    throw 'The HEVC probe must run only when the native decoder returns null.'
}

if ($source -match '\bis not\b|\?\?=|\busing\s+var\b') {
    throw 'The change uses syntax newer than C# 7.3.'
}

'PASS: null native loads preserve WEBM:NATIVE_LOAD_NULL and report the unavailable reused-WinMD stage plus the HEVC probe status.'
