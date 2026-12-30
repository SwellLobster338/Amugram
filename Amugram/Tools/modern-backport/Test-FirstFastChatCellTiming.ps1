$ErrorActionPreference = 'Stop'

$path = Join-Path $PSScriptRoot '../../Amugram/Controls/Cells/ChatCell.xaml.cs'
$source = [IO.File]::ReadAllText((Resolve-Path $path))

foreach ($required in @(
    'private static int _startupFastUpdateSamples;',
    'var measureStartup = _startupFastUpdateSamples < 11;',
    'UpdateChatLastMessage(chat, position, false, false, measureStartup);',
    'public void UpdateChatLastMessage(Chat chat, ChatPosition position = null, bool renderCustomEmoji = true, bool updateMinithumbnail = true, bool traceStartup = false)',
    'ChatCell.fastPhase index=',
    'ChatCell.lastMessagePhase:content=',
    ':draftMs=',
    ':fromMs=',
    ':briefMs=',
    ':customEmojiMs=',
    ':timeMs=',
    ':stateMs=',
    ':otherMs='
)) {
    if (-not $source.Contains($required)) { throw "Missing bounded first-row timing instrumentation: $required" }
}

$update = $source.Substring($source.IndexOf('public void UpdateChatFast(', [StringComparison]::Ordinal))
$update = $update.Substring(0, $update.IndexOf('public void UpdateMessage(', [StringComparison]::Ordinal))
if ($update -notmatch 'var stepStart = measureStartup \? Stopwatch.GetTimestamp\(\) : 0;' -or
    $update -notmatch 'if \(measureStartup\)\s*\{[\s\S]*?ChatCell\.fastPhase index=') {
    throw 'The fast row timing must be conditional and limited to the bounded initial sample set.'
}

'PASS: the first 11 fast rows report separately bounded constructor, phase and last-message segments; later rows skip Stopwatch and log formatting.'
