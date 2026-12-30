$ErrorActionPreference = 'Stop'
$repoRoot = (Resolve-Path "$PSScriptRoot\..\..\..").Path
$diagnostics = [IO.File]::ReadAllText("$repoRoot\Amugram\Amugram\Common\StartupDiagnostics.cs")
$proto = [IO.File]::ReadAllText("$repoRoot\Amugram\Amugram\Services\ProtoService.cs")
$main = [IO.File]::ReadAllText("$repoRoot\Amugram\Amugram\Views\MainPage.xaml.cs")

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

$record = Extract-Method $diagnostics 'public static void RecordChatRowDrain('
$runtime = Extract-Method $diagnostics 'public static string GetChatRowRuntimeState()'
$drain = Extract-Method $main 'private void DrainChatRows()'
$runtimeState = Extract-Method $proto 'private void InitializeCore(bool online)'

if ($record -notmatch 'IsMetricsWindowActive' -or $record -notmatch 'Interlocked\.Add' -or $record -notmatch 'Interlocked\.Increment') {
    throw 'Chat-row metrics must aggregate only while the bounded diagnostics window is active.'
}
if ($diagnostics -notmatch 'MaxSamples = 60' -or $diagnostics -notmatch '_metricsWindowActive, 0') {
    throw 'The startup metrics window must remain bounded and turn off after its sample limit.'
}
if ($drain -notmatch 'StartupDiagnostics\.IsMetricsWindowActive' -or
    $drain -notmatch 'StartupDiagnostics\.RecordChatRowDrain\(' -or
    $drain -notmatch 'finally') {
    throw 'Chat row drains must use bounded aggregate timing, including when a row update throws.'
}
if ($drain -match 'StartupDiagnostics\.(Trace|TraceImmediate|Stage)\(' -or $record -match 'File\.Append') {
    throw 'Per-row diagnostics must not write per-update log entries.'
}
if ($runtime -notmatch 'chatDrainBatches=' -or $runtime -notmatch 'chatDrainRows=' -or $runtime -notmatch 'chatDrainMs=') {
    throw 'Runtime telemetry must expose aggregate batch, realized/queued row, and elapsed fields.'
}
if ($runtimeState -notmatch 'StartupDiagnostics\.GetChatRowRuntimeState\(\)') {
    throw 'Runtime trace must publish the bounded chat-row aggregates.'
}

Write-Output 'PASS: chat-row drain timing is aggregated only inside the 60-second startup window and adds no per-update log writes.'
