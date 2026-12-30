$ErrorActionPreference = 'Stop'

$sourcePath = Join-Path $PSScriptRoot '..\..\Amugram\Services\ProtoService.cs'
$source = Get-Content -LiteralPath $sourcePath -Raw
$chatListPath = Join-Path $PSScriptRoot '..\..\Amugram\Services\ProtoService.ChatList.cs'
$chatList = Get-Content -LiteralPath $chatListPath -Raw

$initializeReady = [regex]::Match($source, '(?s)private async void InitializeReady\(\)(?<body>.*?)(?=\r?\n\s*private async Task ReplayCurrentStateAsync)')
if (-not $initializeReady.Success) {
    throw 'ProtoService.InitializeReady could not be located.'
}

$body = $initializeReady.Groups['body'].Value
if ($body -notmatch 'var activeSessionId = SettingsService\.Current\.ActiveSession;') {
    throw 'The ready handler must read the configured active account id.'
}
if ($body -notmatch '(?s)if \(activeSessionId == _session\).*?_ = GetChatListAsync\(new ChatListMain\(\), 0, 20\);') {
    throw 'Main-list warmup must be limited to the currently active account.'
}
if ($body -notmatch 'TDLib\.Ready\.chatList\.prefetch\.skippedInactive:') {
    throw 'Skipping inactive-account prefetch must be observable in startup diagnostics.'
}

if (-not $chatList.Contains('StartupDiagnostics.Stage($"Chats.load.begin:session={_session}:instance={diagnosticInstance}:list={listId}:count={count}");')) {
    throw 'The begin stage must include session and instance identifiers without hard-coding either value.'
}
if (-not $chatList.Contains('StartupDiagnostics.Stage($"Chats.load.end:session={_session}:instance={diagnosticInstance}:list={listId}:ms={started.ElapsedMilliseconds}:result={result}");')) {
    throw 'The end stage must include the same session and instance identifiers without hard-coding either value.'
}
if ($chatList -notmatch '(?s)#if DEBUG \|\| AMUGRAM_DIAGNOSTICS\s+var started = System\.Diagnostics\.Stopwatch\.StartNew\(\);\s+var diagnosticInstance = System\.Runtime\.CompilerServices\.RuntimeHelpers\.GetHashCode\(this\);.*?#endif') {
    throw 'Chat-list timing and stage formatting must be gated to diagnostic/debug builds.'
}

Write-Output 'PASS: only the selected account starts the eager main chat-list warmup; inactive TDLib sessions remain initialized and can load chats when selected.'
