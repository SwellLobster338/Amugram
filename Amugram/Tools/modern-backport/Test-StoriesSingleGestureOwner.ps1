$ErrorActionPreference = 'Stop'

$path = Join-Path $PSScriptRoot '../../Amugram/Views/MainPage.xaml.cs'
$source = [IO.File]::ReadAllText((Resolve-Path $path))

function Read-Method([string]$name) {
    $start = $source.IndexOf($name, [StringComparison]::Ordinal)
    if ($start -lt 0) { throw "Missing method: $name" }
    $open = $source.IndexOf('{', $start)
    $depth = 0
    for ($i = $open; $i -lt $source.Length; $i++) {
        if ($source[$i] -eq '{') { $depth++ }
        elseif ($source[$i] -eq '}') {
            $depth--
            if ($depth -eq 0) { return $source.Substring($start, $i - $start + 1) }
        }
    }
    throw "Unbalanced method: $name"
}

$move = Read-Method 'private void HandleStoriesPointerMoved(Windows.Foundation.Point current, string source)'
$release = Read-Method 'private void HandleStoriesPointerReleased(Windows.Foundation.Point current, uint pointerId)'
$manipulation = Read-Method 'private void StoriesScrollViewer_ManipulationCompleted(object sender, ManipulationCompletedRoutedEventArgs e)'
$viewChanged = Read-Method 'private void StoriesScrollViewer_ViewChanged(object sender, ScrollViewerViewChangedEventArgs e)'
$searchVisibility = Read-Method 'private void UpdateChatSearchHeaderVisibility(double verticalOffset)'
$collapseForTab = Read-Method 'private void CollapseStoriesForNonChatTab()'
$folderSelection = Read-Method 'private void FolderPager_SelectionChanged(object sender, SelectionChangedEventArgs e)'
$rawMoveTrace = Read-Method 'private void TraceStoriesPointerMove(string source, uint pointerId, Windows.Foundation.Point current)'
$pullGesture = Read-Method 'private bool HandleStoriesPullGesture(double deltaY)'
$xaml = [IO.File]::ReadAllText((Resolve-Path (Join-Path $PSScriptRoot '../../Amugram/Views/MainPage.xaml')))
$root = Read-Method 'private void StoriesList_RootPointerMoved(object sender, PointerRoutedEventArgs e)'

# Native scrolling alone owns the finger movement. Header transitions happen
# after completion, preventing simultaneous list translation and header drag.
if (-not $move.Contains('deltaY >= 44') -or
    -not $move.Contains('CancelDirectManipulations()') -or
    -not $move.Contains('HandleStoriesPullGesture(deltaY)') -or
    -not $move.Contains('if (!_storiesPointerStartedAtTop && !_storiesPointerStartedOnStories)') -or
    $move.Contains('UpdateStoriesPullProgress') -or
    $move.Contains('SetStoriesPullProgress') -or
    -not $release.Contains('HandleStoriesPullGesture(deltaY);') -or
    -not $manipulation.Contains('HandleStoriesPullGesture(deltaY);')) {
    throw 'Keep chat-list movement native and make both release paths commit only after the completed pull.'
}

if ($move.Contains('stories.main.move')) { throw 'HandleStoriesPointerMoved must not trace every raw move.' }
if (-not $rawMoveTrace.Contains('_storiesPointerRawMoveTraced') -or -not $rawMoveTrace.Contains('stories.main.input.move')) {
    throw 'Keep the once-per-gesture raw pointer trace.'
}
if (-not $pullGesture.Contains('chats.searchHeader pullReveal') -or -not $source.Contains('stories.main.pullCapture')) {
    throw 'Keep the pull reveal and capture transition diagnostics.'
}

if (-not $searchVisibility.Contains('verticalOffset > 72') -or
    $searchVisibility.Contains('SetChatSearchHeaderCompact(false, verticalOffset)')) {
    throw 'Ordinary scrolling may hide Search, but returning to the top must not reveal it without a pull.'
}

if ($move.IndexOf('if (!_storiesPointerStartedAtTop && !_storiesPointerStartedOnStories)', [StringComparison]::Ordinal) -gt
    $move.IndexOf('HandleStoriesPullGesture(deltaY)', [StringComparison]::Ordinal)) {
    throw 'Reject pulls that began below the top before any header transition can be committed.'
}

if (-not $viewChanged.Contains('if (_storiesPointerGestureHandled)') -or
    -not $viewChanged.Contains('if (_storiesExpandedTransitionTarget == false)')) {
    throw 'Final ScrollViewer notifications must not reverse a transition committed by that same gesture.'
}

if ($xaml.Contains('ManipulationCompleted="MainHeader_ManipulationCompleted"') -or
    -not $root.Contains('HandleStoriesPointerMoved(point.Position, "windowRoot.routed")')) {
    throw 'The chat-list pointer route must remain the only active Search/Stories pull owner.'
}

if (-not $collapseForTab.Contains('_storiesExpanded = false;') -or
    -not $collapseForTab.Contains('StoriesStripHost.Visibility = Visibility.Collapsed;') -or
    -not $collapseForTab.Contains('_storiesTransitionGeneration++;') -or
    -not $folderSelection.Contains('if (root != 0) CollapseStoriesForNonChatTab();') -or
    $source -notmatch 'CollapseStoriesForNonChatTab\(\);\s*ReleaseStartupChatsGate\(\);') {
    throw 'Leaving Chats must immediately collapse Stories for button navigation and direct pivot swipes.'
}

'PASS: chat scrolling owns the drag; scrolling never reveals headers, and separate threshold pulls reveal Search then Stories.'
