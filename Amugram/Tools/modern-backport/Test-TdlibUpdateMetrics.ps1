$ErrorActionPreference = 'Stop'
$repoRoot = (Resolve-Path "$PSScriptRoot\..\..\..").Path
$diagnostics = [IO.File]::ReadAllText("$repoRoot\Amugram\Amugram\Common\StartupDiagnostics.cs")
$proto = [IO.File]::ReadAllText("$repoRoot\Amugram\Amugram\Services\ProtoService.cs")

function Extract-Method([string]$text, [string]$signature) {
    $start = $text.IndexOf($signature, [StringComparison]::Ordinal)
    if ($start -lt 0) { throw "Missing production method: $signature" }
    $open = $text.IndexOf('{', $start)
    $depth = 0
    for ($i = $open; $i -lt $text.Length; $i++) {
        if ($text[$i] -eq '{') { $depth++ }
        elseif ($text[$i] -eq '}') {
            $depth--
            if ($depth -eq 0) { return $text.Substring($start, $i - $start + 1) }
        }
    }
    throw "Unclosed production method: $signature"
}

$record = Extract-Method $diagnostics 'public static void RecordTdlibUpdateProcessing('
$runtime = Extract-Method $diagnostics 'public static string GetTdlibUpdateRuntimeState()'
$onResult = Extract-Method $proto 'public void OnResult(BaseObject update)'
$categorize = Extract-Method $proto 'private static int GetRuntimeUpdateCategory(BaseObject update)'
$runtimeState = Extract-Method $proto 'private void InitializeCore(bool online)'

if ($record -notmatch 'IsMetricsWindowActive' -or $record -notmatch 'Interlocked\.Add' -or $record -notmatch 'Interlocked\.Increment') {
    throw 'TDLib timing must aggregate only while the bounded metrics window is active.'
}
if ($runtime -notmatch 'tdTotal=' -or $runtime -notmatch 'tdOther=' -or $runtime -notmatch 'tdChat=' -or $runtime -notmatch 'tdMessage=' -or
    $runtime -notmatch 'tdFile=' -or $runtime -notmatch 'tdAction=') {
    throw 'The trace must expose counts and elapsed time for each fixed TDLib update category.'
}
if ($onResult -notmatch 'StartupDiagnostics\.IsMetricsWindowActive[\s\S]*?RecordTdlibUpdateProcessing\(GetRuntimeUpdateCategory\(update\), elapsedTicks\)') {
    throw 'TDLib update categorization must run only while sampling and must use the measured update duration.'
}
if ($categorize -notmatch 'UpdateChatPosition[\s\S]*?UpdateNewMessage[\s\S]*?UpdateFile[\s\S]*?UpdateChatAction') {
    throw 'Chat, message, file and action updates must be separated for runtime attribution.'
}
if ($runtimeState -notmatch 'StartupDiagnostics\.GetTdlibUpdateRuntimeState\(\)') {
    throw 'Runtime trace must publish categorized TDLib update aggregates.'
}

Write-Output 'PASS: TDLib update processing is categorized into fixed aggregate counters only inside the bounded metrics window.'
