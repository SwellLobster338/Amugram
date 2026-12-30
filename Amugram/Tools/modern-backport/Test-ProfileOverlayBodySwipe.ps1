$ErrorActionPreference = 'Stop'

$viewPath = Join-Path $PSScriptRoot '../../Amugram/Views/Chats/ChatSharedMediaView.xaml'
$codePath = Join-Path $PSScriptRoot '../../Amugram/Views/Chats/ChatSharedMediaView.xaml.cs'
$profilePath = Join-Path $PSScriptRoot '../../Amugram/Views/ProfilePage.xaml'
$xaml = [xml][IO.File]::ReadAllText((Resolve-Path $viewPath))
$code = [IO.File]::ReadAllText((Resolve-Path $codePath))
$profile = [xml][IO.File]::ReadAllText((Resolve-Path $profilePath))

function Assert-That([bool]$condition, [string]$message) {
    if (-not $condition) { throw "FAIL: $message" }
}

function Read-Method([string]$signature) {
    $start = $code.IndexOf($signature)
    if ($start -lt 0) { throw "Missing method: $signature" }
    $body = $code.IndexOf('{', $start)
    $depth = 0
    for ($i = $body; $i -lt $code.Length; $i++) {
        if ($code[$i] -eq '{') { $depth++ }
        if ($code[$i] -eq '}' -and --$depth -eq 0) { return $code.Substring($start, $i - $start + 1) }
    }
    throw "Unbalanced method: $signature"
}

$profileMedia = $profile.SelectSingleNode('//*[local-name()="ChatSharedMediaView" and @IsEmbedded="True"]')
Assert-That ($null -ne $profileMedia) 'ProfilePage must host the embedded ChatSharedMediaView runtime control.'
Assert-That ($null -ne $xaml.SelectSingleNode('//*[local-name()="Grid" and @*[local-name()="Name" and namespace-uri()="http://schemas.microsoft.com/winfx/2006/xaml"]="MediaBody"]')) 'The shared-media body must remain the gesture surface.'

$constructor = Read-Method 'public ChatSharedMediaView()'
$attach = Read-Method 'private void AttachGestureToActiveScrollViewer()'
$collect = Read-Method 'private void CollectGestureScrollViewers(DependencyObject root, IList<ScrollViewer> viewers)'
$press = Read-Method 'private void MediaBody_PointerPressed(object sender, PointerRoutedEventArgs e)'
$move = Read-Method 'private void MediaBody_PointerMoved(object sender, PointerRoutedEventArgs e)'
$cancel = Read-Method 'private void MediaBody_PointerCanceled(object sender, PointerRoutedEventArgs e)'
$release = Read-Method 'private void MediaBody_PointerReleased(object sender, PointerRoutedEventArgs e)'
$attachCore = Read-Method 'private void AttachCoreWindowSwipeTracking()'
$detachCore = Read-Method 'private void DetachCoreWindowSwipeTracking()'
$coreMove = Read-Method 'private void SwipeCoreWindow_PointerMoved(CoreWindow sender, PointerEventArgs e)'
$coreRelease = Read-Method 'private void SwipeCoreWindow_PointerReleased(CoreWindow sender, PointerEventArgs e)'
$handleMove = Read-Method 'private void HandleBodySwipeMoved(uint pointerId, Windows.Foundation.Point position, string source, PointerRoutedEventArgs routedArgs)'
$complete = Read-Method 'private void CompleteBodySwipe(uint pointerId, Windows.Foundation.Point position, string source, PointerRoutedEventArgs routedArgs)'
$select = Read-Method 'private void SelectHeaderIndex(int index)'
$target = Read-Method 'private int GetSwipeTarget(double horizontal, double vertical)'
$unload = Read-Method 'private void View_Unloaded(object sender, RoutedEventArgs e)'

foreach ($handler in @('PointerPressed', 'PointerMoved', 'PointerReleased', 'PointerCanceled')) {
    Assert-That ($constructor.Contains("MediaBody.AddHandler(${handler}Event")) "MediaBody must observe $handler for the body swipe lifecycle."
}
foreach ($handler in @('PointerPressed', 'PointerMoved', 'PointerReleased', 'PointerCanceled')) {
    Assert-That (($attach.Contains("scrollViewer.AddHandler(${handler}Event") -and $attach.Contains('), true);'))) "Active nested and profile ScrollViewers must observe handled $handler events after capture."
}
Assert-That ($attach.Contains('CollectGestureScrollViewers(activeContent, next)') -and $attach.Contains('ancestor is ScrollViewer parentScrollViewer')) 'Gesture handlers must follow the selected modern overlay and embedded profile scroll ancestor.'
Assert-That ($attach.Contains('previous.RemoveHandler(PointerPressedEvent') -and $attach.Contains('previous.RemoveHandler(PointerReleasedEvent')) 'Changing tabs must detach stale gesture hooks.'
Assert-That ($unload.Contains('ClearGestureScrollViewers()') -and $unload.Contains('ClearBodySwipeTracking()')) 'Unloading the profile must release pointer state and handler references.'
Assert-That ($press.Contains('PointerDeviceType.Touch') -and $press.Contains('ViewModel?.SelectionMode != ListViewSelectionMode.None')) 'Only an unselected touch interaction may start a tab swipe.'
Assert-That ($press.Contains('if (_swipePointer == e.Pointer.PointerId) return;') -and $press.Contains('GetCurrentPoint(Window.Current.Content as UIElement ?? (UIElement)this).Position')) 'Duplicated press routing must retain one window-space start point.'
Assert-That ($attachCore.Contains('PointerMoved += SwipeCoreWindow_PointerMoved') -and $attachCore.Contains('PointerReleased += SwipeCoreWindow_PointerReleased') -and $detachCore.Contains('PointerMoved -= SwipeCoreWindow_PointerMoved') -and $detachCore.Contains('PointerReleased -= SwipeCoreWindow_PointerReleased')) 'A window-level lifecycle must cover pointers captured outside the routed visual tree and detach afterward.'
Assert-That (-not $attachCore.Contains('PointerCanceled') -and -not $detachCore.Contains('PointerCanceled') -and -not $code.Contains('SwipeCoreWindow_PointerCanceled')) 'CoreWindow cancellation must use only events available in the target SDK.'
Assert-That ($cancel.Contains('ClearBodySwipeTracking()') -and $unload.Contains('ClearBodySwipeTracking()')) 'Routed cancellation and unload must clean up window-level tracking.'
Assert-That ($coreMove.Contains('e.CurrentPoint.Position') -and $coreMove.Contains('e.CurrentPoint.PointerId') -and $coreRelease.Contains('e.CurrentPoint.Position')) 'CoreWindow move/release must use the same window coordinate origin and active pointer ID.'
Assert-That ($move.Contains('GetCurrentPoint(Window.Current.Content as UIElement ?? (UIElement)this).Position') -and $move.Contains('HandleBodySwipeMoved')) 'Routed moves must share the same coordinate basis and gesture decision helper.'
Assert-That ($release.Contains('GetCurrentPoint(Window.Current.Content as UIElement ?? (UIElement)this).Position') -and $release.Contains('CompleteBodySwipe')) 'Routed releases must share the same coordinate basis and completion helper.'
Assert-That ($handleMove.Contains('GetSwipeTarget(horizontal, vertical)') -and $handleMove.Contains('routedArgs.Handled = true;')) 'Only a qualifying horizontal gesture may switch tabs and consume routed input.'
Assert-That ($complete.Contains('GetSwipeTarget(position.X - _swipeStart.X') -and $complete.Contains('ProfileTopRequested?.Invoke')) 'Release must finish a horizontal swipe without dropping the existing vertical-to-top action.'
Assert-That ($target.Contains('Math.Abs(horizontal) < 50') -and $target.Contains('Math.Abs(horizontal) <= Math.Abs(vertical) * 1.5')) 'The swipe threshold must reject taps and vertical profile scrolls.'
Assert-That ($select.Contains('if (index < _modernTabs.Count) SelectModernTab(_modernTabs[index])') -and $select.Contains('ScrollingHost.SelectedIndex = index - _modernTabs.Count')) 'Stories/Archive and legacy Media/Files/Links must share one tab index map.'

$swipeTarget = Read-Method 'private int GetSwipeTarget(double horizontal, double vertical)'
$swipeTarget = $swipeTarget.Replace('private int GetSwipeTarget', 'public int GetSwipeTarget')
$probeSource = @"
using System;
using System.Collections.Generic;
public sealed class SharedMediaSwipeProbe {
 public readonly List<int> _tabs = new List<int> { 0, 1, 2 };
 public readonly List<object> _modernTabs = new List<object>();
 public object _selectedModernTab;
 public readonly SharedMediaSwipeProbeHost ScrollingHost = new SharedMediaSwipeProbeHost();
 $swipeTarget
}
public sealed class SharedMediaSwipeProbeHost { public int SelectedIndex; }
"@
Add-Type -TypeDefinition $probeSource
$probe = [SharedMediaSwipeProbe]::new()
$probe.ScrollingHost.SelectedIndex = 0
Assert-That ($probe.GetSwipeTarget(-100, 0) -eq 1) 'A decisive left swipe advances one legacy tab.'
Assert-That ($probe.GetSwipeTarget(45, 0) -eq -1) 'A short horizontal touch remains a tap.'
Assert-That ($probe.GetSwipeTarget(80, 120) -eq -1) 'A mostly vertical touch remains a scroll.'
Assert-That ($probe.GetSwipeTarget(100, 0) -eq 0) 'A right swipe at the first legacy tab stays in range.'
$probe.ScrollingHost.SelectedIndex = 2
Assert-That ($probe.GetSwipeTarget(-100, 0) -eq 2) 'A left swipe at the last legacy tab stays in range.'
$modernFirst = [object]::new()
$modernSecond = [object]::new()
$probe._modernTabs.Add($modernFirst)
$probe._modernTabs.Add($modernSecond)
$probe._selectedModernTab = $modernFirst
Assert-That ($probe.GetSwipeTarget(-100, 0) -eq 1) 'Modern profile tabs use the same swipe index map.'

Write-Output 'PASS: embedded profile overlays observe captured touch presses/moves/releases; behavioral swipe thresholds/direction/bounds pass; vertical scrolling and modern/legacy tab mapping remain protected.'
