$ErrorActionPreference = 'Stop'

$sourcePath = Join-Path $PSScriptRoot '../../Amugram/Views/ChatView.Bubbles.xaml.cs'
$lifecyclePath = Join-Path $PSScriptRoot '../../Amugram/Views/ChatView.xaml.cs'
$source = [IO.File]::ReadAllText((Resolve-Path $sourcePath))
$lifecycle = [IO.File]::ReadAllText((Resolve-Path $lifecyclePath))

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
    if ($depth -ne 0) { throw "Unbalanced method: $signature" }
    return $text.Substring($start, $index - $start)
}

$visible = Extract-Method $source 'public void ViewVisibleMessages(bool intermediate)'
$mentions = $visible.IndexOf('ViewModel.SetLastViewedMention(message.Id)', [StringComparison]::Ordinal)
$dedupe = $visible.IndexOf('messages.SequenceEqual(_lastReportedVisibleMessageIds)', [StringComparison]::Ordinal)
$send = $visible.IndexOf('CreateLegacyViewMessages(chat.Id, ViewModel.ThreadId, messages, false)', [StringComparison]::Ordinal)
$cache = $visible.IndexOf('_lastReportedVisibleMessageIds = new List<long>(messages)', [StringComparison]::Ordinal)
$automaticMedia = $visible.IndexOf('PlayAutomaticMedia(animations)', [StringComparison]::Ordinal)
if ($mentions -lt 0 -or $dedupe -lt $mentions -or $send -lt $dedupe -or $cache -lt $send -or $automaticMedia -lt $cache) {
    throw 'Repeated identical view reports must be skipped only after mention accounting, and automatic media handling must still run.'
}
if (-not $visible.Contains('var sameChat = _lastReportedVisibleChatId == chat.Id;') -or -not $visible.Contains('if (!sameMessages)')) {
    throw 'Visible-message deduplication must be scoped to the current chat.'
}
if (-not $visible.Contains('_lastReportedVisibleChatId = 0;') -or -not $visible.Contains('_lastReportedVisibleMessageIds = null;')) {
    throw 'Background calls must invalidate the visible-message report cache.'
}
if (-not $visible.Contains('var animations = intermediate ? null : new List<MessageViewModel>')) {
    throw 'Intermediate scroll callbacks must not allocate an autoplay list.'
}
if (-not $visible.Contains('if (!intermediate)') -or -not $visible.Contains('animations.Add(message);')) {
    throw 'Autoplay candidates must only be collected for settled callbacks.'
}
if (-not $visible.Contains('if (!intermediate && animations.Count > 0)')) {
    throw 'Autoplay must still run once a callback is settled.'
}

$unloaded = Extract-Method $lifecycle 'private void OnUnloaded(object sender, RoutedEventArgs e)'
if (-not $unloaded.Contains('_lastReportedVisibleChatId = 0;') -or -not $unloaded.Contains('_lastReportedVisibleMessageIds = null;')) {
    throw 'Navigating away must invalidate the visible-message report cache.'
}

if ($source -match '\bis not\b|\?\?=|\busing\s+var\b' -or $lifecycle -match '\bis not\b|\?\?=|\busing\s+var\b') {
    throw 'The change uses syntax newer than C# 7.3.'
}

'PASS: identical consecutive visible-message sets do not repeat view RPCs; mention/read and autoplay paths remain active.'
