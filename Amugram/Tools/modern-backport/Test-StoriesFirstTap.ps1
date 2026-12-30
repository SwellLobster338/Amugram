$ErrorActionPreference = 'Stop'

$path = Join-Path $PSScriptRoot '../../Amugram/Views/MainPage.xaml.cs'
$source = [IO.File]::ReadAllText((Resolve-Path $path))
$moveStart = $source.IndexOf('private void HandleStoriesPointerMoved(')
$moveEnd = $source.IndexOf('private bool HandleStoriesPullGesture(', $moveStart)
$pressStart = $source.IndexOf('private void HandleStoriesPointerPressed(')
$pressEnd = $source.IndexOf('private void StoriesList_PointerReleased(', $pressStart)
if ($moveStart -lt 0 -or $moveEnd -lt $moveStart -or $pressStart -lt 0 -or $pressEnd -lt $pressStart) {
    throw 'Could not locate Stories pointer press/move handling.'
}
$move = $source.Substring($moveStart, $moveEnd - $moveStart)
$press = $source.Substring($pressStart, $pressEnd - $pressStart)

if ($press.Contains('CancelDirectManipulations()') -or
    $press.Contains('SuppressClickForGesture()') -or
    $move.Contains('SetStoriesPullProgress(') -or
    $source.Contains('UpdateStoriesPullProgress(')) {
    throw 'A tap must not cancel native list movement; do not drive a second continuous header translation during the same drag.'
}

if (-not $source.Contains('_storiesScrollViewer.ManipulationCompleted += StoriesScrollViewer_ManipulationCompleted') -or
    -not $source.Contains('HandleStoriesPullGesture(deltaY);') -or
    -not $source.Contains('offset > 8 || Math.Abs(deltaY) < 44')) {
    throw 'A completed top-of-list pull should reveal Search or Stories, while ordinary chat taps and scrolling remain native.'
}

if (-not $move.Contains('deltaY >= 44') -or
    -not $move.Contains('HandleStoriesPullGesture(deltaY)') -or
    $source.Contains('SetChatSearchHeaderCompact(false, verticalOffset)')) {
    throw 'Search and Stories must open only after explicit, separate downward pulls at the top.'
}

'PASS: chat row taps and scrolling remain native; separate pulls reveal Search then Stories at the top.'
