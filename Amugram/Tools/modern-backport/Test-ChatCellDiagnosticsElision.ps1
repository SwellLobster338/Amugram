$ErrorActionPreference = 'Stop'

$sourcePath = Join-Path $PSScriptRoot '..\..\Amugram\Controls\Cells\ChatCell.xaml.cs'
$source = Get-Content -LiteralPath $sourcePath -Raw

if ($source -notmatch '(?s)#if DEBUG \|\| AMUGRAM_DIAGNOSTICS\s+private static int _startupConstructionSamples;\s+private static int _startupFastUpdateSamples;\s+#endif') {
    throw 'ChatCell startup sample counters must only exist in Debug/Diagnostics builds.'
}
if ($source -notmatch '(?s)public ChatCell\(\)\s*\{\s+#if DEBUG \|\| AMUGRAM_DIAGNOSTICS\s+var sample = Interlocked\.Increment\(ref _startupConstructionSamples\);.*?#else\s+const bool measureStartup = false;\s+#endif') {
    throw 'ChatCell constructor diagnostics must compile away in ordinary Release builds.'
}
if ($source -notmatch '(?s)public void UpdateChatFast\(.*?\)\s*\{\s+#if DEBUG \|\| AMUGRAM_DIAGNOSTICS\s+var measureStartup = _startupFastUpdateSamples < 11;.*?#else\s+const bool measureStartup = false;\s+#endif') {
    throw 'ChatCell fast-update diagnostics must compile away in ordinary Release builds.'
}
if ($source -notmatch '(?s)#if DEBUG \|\| AMUGRAM_DIAGNOSTICS.*?StartupDiagnostics\.Trace\("ChatCell\.construct.*?#endif' -or
    $source -notmatch '(?s)#if DEBUG \|\| AMUGRAM_DIAGNOSTICS.*?StartupDiagnostics\.Trace\("ChatCell\.fastPhase.*?#endif' -or
    $source -notmatch '(?s)#if DEBUG \|\| AMUGRAM_DIAGNOSTICS.*?StartupDiagnostics\.Trace\("ChatCell\.lastMessagePhase.*?#endif') {
    throw 'ChatCell startup diagnostic formatting must be excluded from ordinary Release builds.'
}

Write-Output 'PASS: ChatCell startup counters, Stopwatch sampling and diagnostic string formatting compile only in Debug/Diagnostics builds.'
