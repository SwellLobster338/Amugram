$ErrorActionPreference = 'Stop'
$sourcePath = Join-Path $PSScriptRoot '../../Amugram/Views/MainPage.xaml.cs'
$source = [IO.File]::ReadAllText((Resolve-Path $sourcePath))
$signature = 'private async void ShowStoryVideoFallbackIfNoFramesAsync('
$start = $source.IndexOf($signature, [StringComparison]::Ordinal)
if ($start -lt 0) { throw 'Story fallback method is missing.' }
$open = $source.IndexOf('{', $start)
$depth = 1
$index = $open + 1
while ($index -lt $source.Length -and $depth -gt 0) {
    if ($source[$index] -eq '{') { $depth++ }
    elseif ($source[$index] -eq '}') { $depth-- }
    $index++
}
if ($depth -ne 0) { throw 'Story fallback method has unbalanced braces.' }
$method = $source.Substring($start, $index - $start)
$openedNoFrames = $method.IndexOf('if (opened && (naturalWidth <= 0 || naturalHeight <= 0))', [StringComparison]::Ordinal)
$pause = $method.IndexOf('player.Pause();', [StringComparison]::Ordinal)
$releaseSource = $method.IndexOf('player.Source = null;', [StringComparison]::Ordinal)
$collapse = $method.IndexOf('playerView.Visibility = Visibility.Collapsed;', [StringComparison]::Ordinal)
$activate = $method.IndexOf('softwarePlayer.Visibility = Visibility.Visible;', [StringComparison]::Ordinal)
foreach ($required in @('reason=no-video-frames', 'stories.viewer.video.fallback.pause-native-failed')) {
    if (-not $method.Contains($required)) { throw "Missing bounded native-player pause diagnostic: $required" }
}
if ($openedNoFrames -lt 0 -or $pause -lt $openedNoFrames -or $releaseSource -lt $pause -or $collapse -lt $releaseSource -or $activate -lt $collapse) {
    throw 'Only an opened player with no natural dimensions may be paused/released before the no-frame fallback takes over.'
}
if (-not $method.Contains('if (opened && naturalWidth > 0 && naturalHeight > 0)')) {
    throw 'A ready native video stream must remain on the platform player path.'
}
'PASS: an opened player with no frames is paused and releases its media source before fallback takes over; ready video remains untouched.'
