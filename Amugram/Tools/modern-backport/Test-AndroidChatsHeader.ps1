$ErrorActionPreference = 'Stop'

$xamlPath = Join-Path $PSScriptRoot '../../Amugram/Views/MainPage.xaml'
$codePath = Join-Path $PSScriptRoot '../../Amugram/Views/MainPage.xaml.cs'
$xaml = [IO.File]::ReadAllText((Resolve-Path $xamlPath))
$code = [IO.File]::ReadAllText((Resolve-Path $codePath))

if (-not $xaml.Contains('Text="Amugram"') -or
    -not $xaml.Contains('x:Name="MainHeader"') -or
    $xaml.Contains('ManipulationCompleted="MainHeader_ManipulationCompleted"') -or
    -not $xaml.Contains('ManipulationCompleted="StoriesStripHost_ManipulationCompleted"') -or
    -not $xaml.Contains('x:Name="ClientLogo"') -or
    -not $xaml.Contains('<Canvas Width="720" Height="96">') -or
    -not $xaml.Contains('IsHitTestVisible="False"') -or
    -not $xaml.Contains('Path Data="M0,82 C60,80') -or
    -not $xaml.Contains('Height="48" BackVisibility="Collapsed"') -or
    $xaml -notmatch '<Grid x:Name="ChatSearchPanel"\s+Grid\.Row="1"\s+Height="48"') {
    throw 'The compact chat app bar must show the client title and reserve a separate search row.'
}
$rootTitle = [regex]::Match($xaml, '<TextBlock x:Name="ClientTitle"[^>]*/>').Value
if ([string]::IsNullOrWhiteSpace($rootTitle) -or
    $rootTitle -notmatch 'Grid\.Row="0"' -or
    $rootTitle -notmatch 'Grid\.Column="0"' -or
    $rootTitle -notmatch 'AmugramRootHeaderTitleStyle' -or
    $rootTitle -notmatch 'HorizontalAlignment="Left"' -or
    $rootTitle -notmatch 'VerticalAlignment="Center"' -or
    $xaml -notmatch '<Setter Property="HorizontalAlignment" Value="Left" />[\s\S]*?<Setter Property="VerticalAlignment" Value="Center" />[\s\S]*?<Setter Property="TextAlignment" Value="Left" />' -or
    $xaml.Contains('x:Name="CallsHeading"') -or
    $code -notmatch 'ClientTitle\.Text = SelectedRootTab == 2\s+\? Strings\.Resources\.Calls\s+: SelectedRootTab == 0 && _isArchiveView\s+\? Strings\.Resources\.ArchivedChats\s+: "Amugram";') {
    throw 'All root tabs must share one title element and one layout/style; Calls and Archive must use their localized titles.'
}
if (-not $xaml.Contains('x:Name="StoriesStripHost"') -or
    $xaml -notmatch '<Border x:Name="StoriesStripHost" Height="86"\s+Grid\.Row="0"' -or
    -not $xaml.Contains('x:Name="StoriesStrip"') -or
    $xaml.Contains('x:Name="StoriesPeek"')) {
    throw 'Stories must expand as a full horizontal row beneath the app title, without avatar peek controls.'
}
if ($xaml.Contains('x:Name="NewChatFab"') -or
    $xaml.Contains('Click="ComposeNewMessage_Click"') -or
    -not $xaml.Contains('x:Name="CompactSearch"') -or
    -not $xaml.Contains('Text="Amugram"')) {
    throw 'The floating compose button must be removed while compact search and the client title remain.'
}
if ($code.Contains('MainHeader_ManipulationCompleted') -or
    $xaml.Contains('ManipulationCompleted="MainHeader_ManipulationCompleted"') -or
    -not $code.Contains('StoriesList_PointerPressed') -or
    -not $code.Contains('StoriesList_PointerReleased') -or
    -not $code.Contains('coreWindow.PointerMoved += StoriesList_PointerMoved') -or
    -not $code.Contains('UIElement.PointerMovedEvent') -or
    -not $code.Contains('TryAttachStoriesGestureHandler("scrollViewer.pointerMoved"') -or
    -not $code.Contains('TryAttachStoriesGestureHandler("scrollViewer.pointerReleased"') -or
    -not $code.Contains('_storiesScrollViewer.RemoveHandler(UIElement.PointerMovedEvent') -or
    -not $code.Contains('_storiesScrollViewer.RemoveHandler(UIElement.PointerReleasedEvent') -or
    -not $code.Contains('_storiesScrollViewer.ManipulationMode |= ManipulationModes.TranslateY);') -or
    -not $code.Contains('StoriesList_RoutedPointerMoved') -or
    -not $code.Contains('StoriesList_RoutedPointerReleased') -or
    -not $code.Contains('private void TryAttachStoriesGestureHandler(string name, Action attach)') -or
    -not $code.Contains('stories.main.handler.rejected=') -or
    -not $code.Contains('TryAttachStoriesGestureHandler("scrollViewer.pointerMoved"') -or
    -not $code.Contains('TryAttachStoriesGestureHandler("chatsList.pointerPressed"') -or
    -not $code.Contains('CancelDirectManipulations()') -or
    -not $code.Contains('StoriesList_RoutedPointerPressed') -or
    -not $code.Contains('private bool ShouldCollapseStoriesForListScroll(double verticalOffset)') -or
    -not $code.Contains('verticalOffset > 56') -or
    -not $code.Contains('private void UpdateChatSearchHeaderVisibility(double verticalOffset)') -or
    -not $code.Contains('verticalOffset > 72') -or
    -not $code.Contains('if (!_chatSearchCompact && verticalOffset > 72)') -or
    -not $code.Contains('private void SetChatSearchHeaderCompact(bool compact, double verticalOffset)') -or
    -not $code.Contains('var revealSearch = !_storiesExpanded && _chatSearchCompact && deltaY >= 44') -or
    -not $code.Contains('QueueChatSearchHeaderCompact(false)') -or
    -not $code.Contains('deltaY >= 44') -or
    -not $code.Contains('deltaY <= -44') -or
    -not $code.Contains('QueueStoriesExpanded(expandStories)') -or
    -not $code.Contains('SetStoriesExpanded(expanded)') -or
    $code.Contains('PageHeader.Height =')) {
    throw 'Stories must open on a downward top-of-list gesture, close on an upward gesture/scroll, and expand outside the fixed app bar.'
}
if ($code.Contains('_storiesScrollViewer.AddHandler(UIElement.Manipulation')) {
    throw 'Windows 10 Mobile 15063 rejects routed manipulation handlers on the template ScrollViewer; use the supported pointer routes.'
}
if ($code -notmatch 'private void StoriesList_RoutedPointerPressed\(object sender, PointerRoutedEventArgs e\)\s*\{\s*HandleStoriesPointerPressed\(e\.GetCurrentPoint\(this\)\.Position, e\.Pointer\.PointerId, e\.Pointer\);' -or
    $code -notmatch 'private void StoriesList_PointerPressed\(CoreWindow sender, PointerEventArgs e\)\s*\{\s*Windows\.Foundation\.Point pagePoint;\s*if \(TryGetMainPagePointFromCoreWindow\(e\.CurrentPoint\.Position, out pagePoint\)\)\s*\{\s*HandleStoriesPointerPressed\(pagePoint, e\.CurrentPoint\.PointerId, null\);' -or
    $code -notmatch 'private bool TryGetMainPagePointFromCoreWindow\([\s\S]*?root\.TransformToVisual\(this\)[\s\S]*?TransformPoint\(coreWindowPoint\)' -or
    $code -notmatch 'if \(_storiesPointerPressed && _storiesPointerId == pointerId\)') {
    throw 'Window-level and routed touch presses must share MainPage coordinates; duplicate delivery of one pointer must preserve the initial coordinates.'
}
if ($code -notmatch 'private bool CanShowStoriesRail\s*=>\s*ShowStoriesOnMainPage && _storiesExpanded &&\s*SelectedRootTab == 0 && !IsChatSearchActive;' -or
    $code -notmatch 'private bool IsChatSearchActive\s*=>\s*SearchField\.Visibility == Visibility\.Visible;' -or
    $code -notmatch 'private bool IsChatSearchHeaderRevealed\s*=>\s*!_chatSearchCompact &&\s*ChatSearchPanel != null && ChatSearchPanel\.Visibility == Visibility\.Visible && !IsChatSearchActive;' -or
    $code -notmatch 'var revealSearch = !_storiesExpanded && _chatSearchCompact && deltaY >= 44;\s*var expandStories = !_storiesExpanded && IsChatSearchHeaderRevealed && deltaY >= 44;' -or
    $code -notmatch 'private void SetStoriesExpanded\(bool expanded\)[\s\S]*?if \(expanded\)[\s\S]*?StoriesStripHost\.Visibility = Visibility\.Visible') {
    throw 'The Android pull sequence must reveal the collapsed chat-search header first, then Stories on the next pull; only active query search may block the rail.'
}
foreach ($action in @(
    'AddAction(Strings.Resources.NewGroup',
    'AddAction(Strings.Resources.NewSecretChat',
    'AddAction(Strings.Resources.NewChannel',
    'AddAction(Strings.Resources.SavedMessages',
    'AddAction(Strings.Additional.News',
    'proxy.Click += Proxy_Click;'
)) {
    if (-not $code.Contains($action)) { throw "The Android-style overflow lost a route: $action" }
}

[xml]$parsed = $xaml
Write-Output 'Android-style chats header source and XAML contracts passed.'
