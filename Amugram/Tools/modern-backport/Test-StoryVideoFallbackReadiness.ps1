$ErrorActionPreference = 'Stop'

$sourcePath = Join-Path $PSScriptRoot '../../Amugram/Views/MainPage.xaml.cs'
$source = [IO.File]::ReadAllText((Resolve-Path $sourcePath))

function Extract-Method([string]$text, [string]$signature) {
    $start = $text.IndexOf($signature, [StringComparison]::Ordinal)
    if ($start -lt 0) { throw "Production method is missing: $signature" }
    $open = $text.IndexOf('{', $start)
    if ($open -lt 0) { throw "Production method has no body: $signature" }
    $depth = 1
    $index = $open + 1
    while ($index -lt $text.Length -and $depth -gt 0) {
        if ($text[$index] -eq '{') { $depth++ }
        elseif ($text[$index] -eq '}') { $depth-- }
        $index++
    }
    if ($depth -ne 0) { throw "Unbalanced method: $signature" }
    return $text.Substring($start, $index - $start)
}

$method = Extract-Method $source 'private async void ShowStoryVideoFallbackIfNoFramesAsync('
if (-not $method.Contains('Func<bool> mediaOpened')) {
    throw 'Story fallback must receive an explicit MediaOpened readiness callback.'
}
if (-not $method.Contains('opened = mediaOpened != null && mediaOpened();')) {
    throw 'Story fallback does not consult the MediaOpened readiness callback.'
}

$waitAt = $method.IndexOf('while (!knownSoftwareVideo && waitedMilliseconds < maximumWaitMilliseconds)', [StringComparison]::Ordinal)
$timeoutAt = $method.IndexOf('stories.viewer.video.fallback.timeout', [StringComparison]::Ordinal)
if ($waitAt -lt 0 -or $timeoutAt -lt $waitAt) {
    throw 'Fallback timeout diagnostics must be emitted after the bounded readiness loop.'
}
$firstPlayerStateAt = $method.IndexOf('var playbackSession = player.PlaybackSession', $waitAt, [StringComparison]::Ordinal)
$sessionGuardAt = $method.IndexOf('if (sessionVersion != _activeStorySessionVersion)', $waitAt, [StringComparison]::Ordinal)
$playerGuardAt = $method.IndexOf('if (!ReferenceEquals(_activeStoryPlayer, player))', $delayAt, [StringComparison]::Ordinal)
$invalidStaleGuardOrder = $firstPlayerStateAt -lt 0 -or $sessionGuardAt -lt $waitAt -or $sessionGuardAt -gt $firstPlayerStateAt -or $playerGuardAt -lt $sessionGuardAt -or $playerGuardAt -gt $firstPlayerStateAt
if ($invalidStaleGuardOrder) {
    throw 'The fallback readiness poll must confirm the current session and player before every PlaybackSession read.'
}
$invalidStateFailureGuard = -not $method.Contains('stories.viewer.video.fallback.state-failed') -or -not $method.Contains('reason=stale-player-state')
if ($invalidStateFailureGuard) {
    throw 'Disposed or invalidated playback state must be handled without escaping the async-void fallback.'
}
$timeoutLog = $method.Substring($timeoutAt, [Math]::Min(500, $method.Length - $timeoutAt))
foreach ($required in @('opened=', 'state=', 'natural=', 'naturalWidth', 'naturalHeight')) {
    if (-not $timeoutLog.Contains($required)) { throw "Fallback timeout diagnostics are missing: $required" }
}

if (-not $method.Contains('if (opened && naturalWidth > 0 && naturalHeight > 0)')) {
    throw 'Fallback must skip only when MediaOpened and both natural dimensions confirm readiness.'
}
if ($method -match 'if\s*\(\s*naturalWidth\s*>\s*0\s*&&\s*naturalHeight\s*>\s*0\s*\)') {
    throw 'Natural dimensions alone must not suppress the software fallback.'
}
foreach ($required in @(
    'const int maximumWaitMilliseconds = 2500;',
    'const int mediaOpenedGraceMilliseconds = 200;',
    'const int readinessPollMilliseconds = 100;',
    'await Task.Delay(readinessPollMilliseconds);',
    'waitedMilliseconds - openedWithoutFramesAtMilliseconds >= mediaOpenedGraceMilliseconds',
    'stories.viewer.video.fallback.early',
    'reason=opened-without-frames')) {
    if (-not $method.Contains($required)) { throw "Fallback responsiveness policy is missing: $required" }
}

foreach ($reason in @('stale-session', 'player-changed', 'view-missing', 'media-ready')) {
    $marker = "stories.viewer.video.fallback.skip story="
    $reasonMarker = "reason=$reason"
    if (-not $method.Contains($marker) -or -not $method.Contains($reasonMarker)) {
        throw "Fallback skip reason is not observable: $reason"
    }
}

$openedHandlerAt = $source.IndexOf('videoPlayer.MediaOpened +=', [StringComparison]::Ordinal)
if ($openedHandlerAt -lt 0) { throw 'Story player MediaOpened handler is missing.' }
$handlerEnd = $source.IndexOf('};', $openedHandlerAt, [StringComparison]::Ordinal)
if ($handlerEnd -lt 0) { throw 'Story player MediaOpened handler has no end.' }
$openedHandler = $source.Substring($openedHandlerAt, $handlerEnd - $openedHandlerAt)
if ($openedHandler -notmatch 'Interlocked\.Exchange\(ref\s+mediaOpened\s*,\s*1\)') {
    throw 'MediaOpened handler must atomically set the readiness flag passed to the fallback.'
}

$fallbackCallAt = $source.IndexOf('ShowStoryVideoFallbackIfNoFramesAsync(', [StringComparison]::Ordinal)
$methodStart = $source.IndexOf('private async void ShowStoryVideoFallbackIfNoFramesAsync(', [StringComparison]::Ordinal)
if ($fallbackCallAt -lt 0 -or $fallbackCallAt -ge $methodStart) {
    throw 'Story fallback call site is missing.'
}
$callOpen = $source.IndexOf('(', $fallbackCallAt)
$callEnd = $source.IndexOf(');', $callOpen, [StringComparison]::Ordinal)
if ($callEnd -lt 0) { throw 'Story fallback call has no end.' }
$fallbackCall = $source.Substring($callOpen, $callEnd - $callOpen)
if ($fallbackCall -notmatch 'mediaOpened') {
    throw 'The MediaOpened readiness flag is not passed to the fallback call.'
}

'PASS: story video fallback waits, logs timeout state and dimensions, uses the MediaOpened readiness signal, and reports each skip reason.'
