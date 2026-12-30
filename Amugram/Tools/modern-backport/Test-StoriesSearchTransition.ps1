$ErrorActionPreference = 'Stop'

$xamlPath = Join-Path $PSScriptRoot '../../Amugram/Views/MainPage.xaml'
$codePath = Join-Path $PSScriptRoot '../../Amugram/Views/MainPage.xaml.cs'
$xaml = [IO.File]::ReadAllText((Resolve-Path $xamlPath))
$code = [IO.File]::ReadAllText((Resolve-Path $codePath))

function Read-Method([string]$name) {
    $start = $code.IndexOf($name, [StringComparison]::Ordinal)
    if ($start -lt 0) { throw "Missing method: $name" }
    $open = $code.IndexOf('{', $start)
    $depth = 0
    for ($i = $open; $i -lt $code.Length; $i++) {
        if ($code[$i] -eq '{') { $depth++ }
        elseif ($code[$i] -eq '}') { $depth--; if ($depth -eq 0) { return $code.Substring($start, $i - $start + 1) } }
    }
    throw "Unbalanced method: $name"
}

if ($xaml -notmatch '<RowDefinition Height="Auto"/>\s*<RowDefinition Height="Auto"/>\s*<RowDefinition Height="Auto"/>\s*<RowDefinition/>') {
    throw 'Stories/search rows must size from their animated children instead of jumping between fixed heights.'
}
if ($xaml -notmatch '<Border x:Name="StoriesStripHost" Height="86"') { throw 'Stories rail needs a stable expanded height for the transition.' }
foreach ($required in @('CreateInsetClip(0, 0, 0,',
    'CreateScopedBatch(CompositionBatchTypes.Animation)', 'StartAnimation("BottomInset"',
    'CreateVector3KeyFrameAnimation()', 'StartAnimation("Translation"',
    'ElementCompositionPreview.SetIsTranslationEnabled(element, true)',
    'ChatSearchPanel.Height = 48')) {
    if (-not $code.Contains($required)) { throw "Missing smooth reversible transition contract: $required" }
}
$stories = Read-Method 'private void SetStoriesExpanded(bool expanded)'
$animator = Read-Method 'private void AnimateStoriesComposition(double fromProgress, double toProgress, int generation, Action completed)'
$searchAnimator = Read-Method 'private void AnimateSearchComposition(double fromProgress, double toProgress, int generation, Action completed)'
$updates = Read-Method 'private void UpdateActiveStories(ChatActiveStories active)'
$pointerMove = Read-Method 'private void HandleStoriesPointerMoved(Windows.Foundation.Point current, string source)'
$pullCommit = Read-Method 'private bool HandleStoriesPullGesture(double deltaY)'
$viewChanged = Read-Method 'private void StoriesScrollViewer_ViewChanged(object sender, ScrollViewerViewChangedEventArgs e)'
$pointerPress = Read-Method 'private void HandleStoriesPointerPressed(Windows.Foundation.Point point, uint pointerId'
$pointerRelease = Read-Method 'private void HandleStoriesPointerReleased(Windows.Foundation.Point current, uint pointerId)'
$detach = Read-Method 'private void DetachStoriesFromChatScrollViewer()'
if (-not $animator.Contains('AnimateHeaderTranslation(element, (float)(-86 * (1 - fromProgress))') -or
    -not $animator.Contains('(float)(-86 * (1 - toProgress))') -or
    -not $animator.Contains('_storiesRailClip.StopAnimation("BottomInset")') -or
    -not $searchAnimator.Contains('AnimateHeaderTranslation(element, (float)(-48 * (1 - fromProgress))') -or
    -not $searchAnimator.Contains('(float)(-48 * (1 - toProgress))') -or
    -not $searchAnimator.Contains('_searchHeaderClip.StopAnimation("BottomInset")')) {
    throw 'Transitions must animate compositor clips and post-layout translations, stopping the previous animation for reversals.'
}
$storySeed = $animator.IndexOf('_storiesRailClip.BottomInset = (float)(86 * (1 - fromProgress));', [StringComparison]::Ordinal)
$storyStop = $animator.IndexOf('_storiesRailClip.StopAnimation("BottomInset")', [StringComparison]::Ordinal)
$searchSeed = $searchAnimator.IndexOf('_searchHeaderClip.BottomInset = (float)(48 * (1 - fromProgress));', [StringComparison]::Ordinal)
$searchStop = $searchAnimator.IndexOf('_searchHeaderClip.StopAnimation("BottomInset")', [StringComparison]::Ordinal)
if ($storySeed -lt 0 -or $storyStop -lt 0 -or $storySeed -gt $storyStop -or
    $searchSeed -lt 0 -or $searchStop -lt 0 -or $searchSeed -gt $searchStop) {
    throw 'Reversing a clip animation must seed its base value from the current progress before stopping.'
}
if ($code.Contains('AnimateHeaderHeight(') -or $code.Contains('EnableDependentAnimation = true') -or
    (Read-Method 'private void AnimateHeaderTranslation(FrameworkElement element, float from, float to)').Contains('StartAnimation("Offset"')) {
    throw 'Search/Stories transitions must avoid layout-dependent Height and layout-owned Visual.Offset.'
}
if (-not $animator.Contains('generation != _storiesTransitionGeneration') -or
    -not $searchAnimator.Contains('generation != _searchTransitionGeneration')) {
    throw 'Stale animation callbacks must not finalize after the user reverses direction.'
}
if ($updates.Contains('StoriesStripHost.Visibility =')) { throw 'Active-story list updates must not snap visibility during an in-flight close.' }
if (-not $stories.Contains('if (_storiesExpandedTransitionTarget == expanded) return;') -or
    -not $stories.Contains('var generation = ++_storiesTransitionGeneration;') -or
    -not $animator.Contains('generation != _storiesTransitionGeneration')) {
    throw 'Repeated expand/collapse callbacks must be idempotent and stale animation completions ignored.'
}
if (-not (Read-Method 'private double GetTransitionProgress(bool running, double from, double to, DateTime startedAt, double settled)').Contains('return from + ((to - from) * eased);')) {
    throw 'Rapid reversal must continue from the estimated in-flight progress, not jump to a hidden or expanded endpoint.'
}
if (-not $code.Contains('private double _searchProgress = 1;')) {
    throw 'The search header starts visible in XAML, so its initial transition progress must start expanded too.'
}
if ($code.Contains('_storiesScrollViewer.ViewChanging += StoriesScrollViewer_ViewChanging') -or
    $viewChanged.Contains('if (e.IsIntermediate || _storiesScrollViewer == null)') -or
    -not $viewChanged.Contains('var verticalOffset = _storiesScrollViewer.VerticalOffset;') -or
    -not $viewChanged.Contains('SetStoriesExpanded(false)') -or
    -not $viewChanged.Contains('UpdateChatSearchHeaderVisibility(verticalOffset)')) {
    throw 'Update Search/Stories at their scroll thresholds instead of waiting for inertia to settle.'
}
if (-not $stories.Contains('if (_compactSearchAfterStoriesCollapse)') -or
    -not $stories.Contains('SetChatSearchHeaderCompact(true, _storiesScrollViewer?.VerticalOffset ?? 0)')) {
    throw 'When both headers need to collapse, sequence search after the Stories row to avoid competing translation animations.'
}
if ($stories.Contains('ChangeView(null, 0, null, true)')) {
    throw 'Expanding Stories at the top must not force a second list scroll that can snap the viewport.'
}
if (-not $pointerMove.Contains('deltaY >= 44') -or
    -not $pointerMove.Contains('HandleStoriesPullGesture(deltaY)') -or
    -not $pullCommit.Contains('_storiesPointerGestureHandled = true;')) {
    throw 'The early Lumia input path must commit once after the pull threshold, with duplicate completion events ignored.'
}
if ($code.Contains('VerticalScrollMode =') -or
    -not $pointerMove.Contains('deltaY >= 44') -or
    -not $pointerMove.Contains('CancelDirectManipulations()') -or
    $pointerMove.Contains('SetStoriesPullProgress(') -or
    $code.Contains('UpdateStoriesPullProgress(') -or
    $code.Contains('SetChatSearchHeaderCompact(false, verticalOffset)')) {
    throw 'Keep pointer motion with native list scrolling; ordinary scrolling must not reveal Search without an explicit pull.'
}
if (-not $pointerRelease.Contains('HandleStoriesPullGesture(deltaY);') -or
    -not $code.Contains('private void StoriesScrollViewer_ManipulationCompleted') -or
    -not $code.Contains('HandleStoriesPullGesture(deltaY);')) {
    throw 'Support both the raw pointer path and the ScrollViewer manipulation completion path.'
}
if (-not $pointerPress.Contains('_storiesPointerStartedOnStories = startedOnStories;') -or
    -not $code.Contains('private bool _storiesPointerStartedOnStories;')) {
    throw 'The gesture must remember whether it began on the Stories rail so chat-list scrolling can remain native.'
}
$refresh = $code.Substring($code.IndexOf('private void RefreshStoriesPeek()', [StringComparison]::Ordinal))
$refresh = $refresh.Substring(0, $refresh.IndexOf('private bool CanShowStoriesRail', [StringComparison]::Ordinal))
if ($refresh.Contains('StoriesStripHost.Visibility =')) { throw 'RefreshStoriesPeek must not cancel an in-flight close animation.' }
'PASS: Stories/search use compositor transitions; normal scrolling remains native and only compacts Search, separate Lumia pulls reveal Search then Stories, and Stories closes during upward list scrolling.'
