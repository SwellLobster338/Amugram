$ErrorActionPreference = 'Stop'
$source = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Views/MainPage.xaml.cs'))
$xaml = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Views/MainPage.xaml'))
$list = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Controls/ChatsListView.cs'))
foreach ($required in @(
    'private bool _startupChatsGateActive = true;',
    'public double StartupChatsMaxHeight => _startupChatsGateActive',
    '_startupChatsOriginalMaxHeight = double.PositiveInfinity;',
    'HomeChatsList.StartupFirstChatRowPopulating += HomeChatsList_StartupFirstChatRowPopulating;',
    'CompositionTarget.Rendering += StartupChats_FirstRowRendering;',
    'if (++_startupChatsRenderingPasses < 2) return;',
    'HomeChatsList.MaxHeight = _startupChatsOriginalMaxHeight;',
    'ReleaseStartupChatsGate();'
)) {
    if (-not $source.Contains($required)) { throw "Missing first-row startup gate invariant: $required" }
}
if ($xaml -notmatch '<local:ChatsPage x:Name="HomeChatsList"\s*MaxHeight="\{x:Bind StartupChatsMaxHeight, Mode=OneWay\}"') {
    throw 'The initial viewport cap must apply during XAML initialization, before ChatCell realization starts.'
}
$unloaded = $source.Substring($source.IndexOf('private void OnUnloaded', [StringComparison]::Ordinal))
if (-not $unloaded.Substring(0, $unloaded.IndexOf('public void OnAuthorizationReady', [StringComparison]::Ordinal)).Contains('ReleaseStartupChatsGate(false);')) {
    throw 'The startup viewport cap must be released when MainPage unloads.'
}
if ($source -notmatch '(?s)if \(value != 0\)\s*\{\s*CollapseStoriesForNonChatTab\(\);\s*ReleaseStartupChatsGate\(\);') {
    throw 'Switching away from Chats must release the temporary viewport cap.'
}
$releaseStart = $source.IndexOf('private void ReleaseStartupChatsGate(', [StringComparison]::Ordinal)
$releaseEnd = $source.IndexOf('private void OnLoaded(', $releaseStart, [StringComparison]::Ordinal)
$release = $source.Substring($releaseStart, $releaseEnd - $releaseStart)
if ($release.IndexOf('NotifyPropertyChanged(nameof(StartupChatsMaxHeight));', [StringComparison]::Ordinal) -lt 0 -or
    $release.IndexOf('Main.chatlist.firstRowGate.released', [StringComparison]::Ordinal) -lt 0 -or
    $release.IndexOf('AttachStoriesToChatScrollViewer();', [StringComparison]::Ordinal) -lt 0 -or
    $release.IndexOf('Main.chatlist.firstRowGate.released', [StringComparison]::Ordinal) -gt
    $release.IndexOf('AttachStoriesToChatScrollViewer();', [StringComparison]::Ordinal)) {
    throw 'Main-page Stories handlers must be attached only after the initial chat row gate is released.'
}
if ($release -notmatch 'if \(attachStories && ShowStoriesOnMainPage &&') {
    throw 'Unloading the page must release the gate without reattaching Stories handlers.'
}
$loadedStart = $source.IndexOf('private void OnLoaded(', [StringComparison]::Ordinal)
$loadedEnd = $source.IndexOf('private void DisableRootPivotSwipe(', $loadedStart, [StringComparison]::Ordinal)
$loaded = $source.Substring($loadedStart, $loadedEnd - $loadedStart)
if ($loaded -notmatch 'ShowStoriesOnMainPage && !_startupChatsGateActive') {
    throw 'OnLoaded must defer Stories setup while the startup chat gate is active.'
}
if ($loaded.IndexOf('StartStartupChatsFallbackTimer();', [StringComparison]::Ordinal) -lt 0 -or
    $source -notmatch 'Interval = TimeSpan\.FromSeconds\(2\)' -or
    $source -notmatch 'Main\.chatlist\.firstRowGate\.fallback' -or
    $source -notmatch 'if \(_startupChatsGateActive && !_unloaded\)') {
    throw 'An empty/failed chat load must release the startup cap and attach Stories after a bounded fallback.'
}
$phase = $list.IndexOf('if (args.Phase == 0)', [StringComparison]::Ordinal)
$notify = $list.IndexOf('StartupFirstChatRowPopulating?.Invoke(this, EventArgs.Empty);', $phase, [StringComparison]::Ordinal)
$update = $list.IndexOf('content.UpdateChatFast(', $phase, [StringComparison]::Ordinal)
if ($phase -lt 0 -or $notify -lt $phase -or $update -lt $notify) {
    throw 'The one-shot notification must run at the start of phase 0 before UpdateChatFast.'
}
if ($list.IndexOf('StartupFirstChatRowPopulating = null;', $notify, [StringComparison]::Ordinal) -lt $notify) {
    throw 'The first-chat notification must be one-shot.'
}
'PASS: the first phase-0 row gets its compositor frame before the viewport expands and Stories handlers attach; unload restores the list without reattaching Stories.'
