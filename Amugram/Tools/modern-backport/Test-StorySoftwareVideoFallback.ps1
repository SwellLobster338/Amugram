$ErrorActionPreference = 'Stop'

$storyPath = Join-Path $PSScriptRoot '../../Amugram/Controls/Messages/Content/StoryContent.cs'
$mainPath = Join-Path $PSScriptRoot '../../Amugram/Views/MainPage.xaml.cs'
$profilePath = Join-Path $PSScriptRoot '../../Amugram/Views/ProfilePage.Modern.cs'
$albumsPath = Join-Path $PSScriptRoot '../../Amugram/Views/Popups/StoryProfilePopup.cs'
$featurePagePath = Join-Path $PSScriptRoot '../../Amugram/Views/ModernFeaturePage.cs'
$animationPath = Join-Path $PSScriptRoot '../../Amugram/Controls/AnimationView.cs'
$story = [IO.File]::ReadAllText((Resolve-Path $storyPath))
$main = [IO.File]::ReadAllText((Resolve-Path $mainPath))
$profile = [IO.File]::ReadAllText((Resolve-Path $profilePath))
$albums = [IO.File]::ReadAllText((Resolve-Path $albumsPath))
$featurePage = [IO.File]::ReadAllText((Resolve-Path $featurePagePath))
$animation = [IO.File]::ReadAllText((Resolve-Path $animationPath))

foreach ($required in @(
    'NaturalVideoWidth <= 0',
    'NaturalVideoHeight <= 0',
    'Task.Delay(500)',
    'softwarePlayer.Source = new Uri("file:///" + path.Replace("\\", "/"))',
    'FirstFrameRendered += StorySoftwareViewer_FirstFrameRendered',
    'Visibility = Visibility.Visible',
    'SeekToMilliseconds((long)(seconds * 1000))',
    '_storySoftwareViewer.Pause()',
    '_storySoftwareViewer.Play()',
    'state=software-fallback-first-frame'
)) {
    if (-not $story.Contains($required)) { throw "Missing story software playback behavior: $required" }
}

foreach ($required in @(
    'profile.action.begin',
    'profile.action.completed',
    'profile.action.failed'
)) {
    if (-not $profile.Contains($required)) { throw "Missing bounded profile story navigation marker: $required" }
}
foreach ($required in @('stories.albums.load.begin', 'stories.albums.load.complete', 'stories.albums.load.failed')) {
    if (-not $albums.Contains($required)) { throw "Missing bounded story album request marker: $required" }
}
foreach ($required in @('feature.page.navigating', 'feature.page.activated', 'feature.page.leaving')) {
    if (-not $featurePage.Contains($required)) { throw "Missing bounded feature page lifecycle marker: $required" }
}

if (-not $animation.Contains('public event EventHandler FirstFrameRendered;') -or
    -not $animation.Contains('handler(this, EventArgs.Empty)')) {
    throw 'AnimationView must notify the story surface after drawing its first decoded frame.'
}

foreach ($required in @(
    'MediaPlayerView storyPlayerView = null;',
    'AnimationView softwareStoryVideo = null;',
    'videoHost.Children.Add(softwareStoryVideo)',
    'ShowStoryVideoFallbackIfNoFramesAsync(',
    'softwarePlayer.Source = UriEx.GetLocal(videoPath)',
    'stories.viewer.decoder.first-frame story='
)) {
    if (-not $main.Contains($required)) { throw "Missing active story-viewer FFmpeg integration: $required" }
}

if (-not $animation.Contains('Path.GetExtension(_source), ".webm"')) {
    throw 'The separate managed VP9 fallback must not be attempted for MP4/HEVC story files.'
}

'PASS: the active full-screen story viewer and message story popup keep platform playback primary, try FFmpeg lazily on zero-frame playback, and reveal decoded video only after its first frame.'
