$ErrorActionPreference = 'Stop'

$sourcePath = Join-Path $PSScriptRoot '../../Amugram/Views/MainPage.xaml.cs'
if (-not (Test-Path -LiteralPath $sourcePath)) { throw "Missing MainPage source: $sourcePath" }
$source = [IO.File]::ReadAllText((Resolve-Path $sourcePath))

$start = $source.IndexOf('private async Task OpenActiveStoryAsync(', [StringComparison]::Ordinal)
if ($start -lt 0) { throw 'Could not find OpenActiveStoryAsync.' }
$open = $source.IndexOf('{', $start)
$depth = 0
$end = -1
for ($index = $open; $index -lt $source.Length; $index++) {
    if ($source[$index] -eq '{') { $depth++ }
    elseif ($source[$index] -eq '}') {
        $depth--
        if ($depth -eq 0) { $end = $index; break }
    }
}
if ($end -lt 0) { throw 'OpenActiveStoryAsync has unbalanced braces.' }
$method = $source.Substring($start, $end - $start + 1)

$prefetch = $method.IndexOf('var videoThumbnailTask = isVideo && file != null && videoThumbnailFile != null', [StringComparison]::Ordinal)
$videoAwait = $method.IndexOf('file = await EnsureStoryFileAsync(file);', [StringComparison]::Ordinal)
$popup = $method.IndexOf('nextPopup = new Popup', [StringComparison]::Ordinal)
if ($prefetch -lt 0 -or $videoAwait -lt 0 -or $popup -lt 0) {
    throw 'Story video and thumbnail tasks must both be present before popup creation.'
}
if (-not ($prefetch -lt $videoAwait -and $videoAwait -lt $popup)) {
    throw 'Optional thumbnail prefetch and required video readiness must precede popup creation.'
}
if (-not $method.Substring($prefetch, $videoAwait - $prefetch).Contains('EnsureStoryFileAsync(videoThumbnailFile)')) {
    throw 'Thumbnail download must start concurrently with the required video-file readiness wait.'
}
if ($method.Contains('await videoThumbnailTask')) {
    throw 'The Story viewer must not wait for the optional thumbnail before opening.'
}
if (-not $method.Contains('videoThumbnailTask.Status == TaskStatus.RanToCompletion')) {
    throw 'Only an already-ready thumbnail may be included in the initial viewer.'
}
$thumbnailLoader = $source.IndexOf('private async Task LoadStoryThumbnailAsync(', [StringComparison]::Ordinal)
if ($thumbnailLoader -lt 0) { throw 'Late thumbnail loading must remain a background task.' }
$loaderBody = $source.Substring($thumbnailLoader)
foreach ($required in @('await thumbnailTask;', 'sessionVersion != _activeStorySessionVersion',
    '!ReferenceEquals(_activeStoryPlayer, player)', '!ReferenceEquals(_activeStoryMedia, videoHost)',
    'softwarePlayer.HasRenderedFrame')) {
    if (-not $loaderBody.Contains($required)) { throw "Late thumbnail attachment is missing guard: $required" }
}
if (-not $method.Contains('_activeStoryMedia = nextMedia;') -or -not $method.Contains('nextMedia = media;')) {
    throw 'The active media reference must be published so replacement and late-thumbnail work follow viewer lifetime.'
}
if (-not $method.Contains('_activeStoryClosing || sessionVersion != _activeStorySessionVersion')) {
    throw 'The story session generation check must remain after file readiness.'
}

'PASS: Optional Story thumbnail download never blocks popup creation; late attachment checks active session, media identity, and decoded-frame state.'
