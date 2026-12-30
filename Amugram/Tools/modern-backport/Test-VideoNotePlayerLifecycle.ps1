$ErrorActionPreference = 'Stop'
$source = Get-Content -Raw (Join-Path $PSScriptRoot '../../Amugram/Controls/MediaPlayerView.cs')
foreach ($pattern in @(
    'RegisterPropertyChangedCallback\(MediaPlayerProperty, OnVideoPlayerChanged\)',
    'UnregisterPropertyChangedCallback\(MediaPlayerProperty, _videoPlayerChangedToken.Value\)',
    'private void OnVideoPlayerChanged\(DependencyObject sender, DependencyProperty property\)\s*\{\s*ReleaseRoundVideoSurface\(\);\s*TryEnableRoundVideoNoteSurface\(\);',
    'CircleMaskLoadCompleted',
    'Opacity = 0;'
)) {
    if ($source -notmatch $pattern) { throw "Missing video-note lifecycle contract: $pattern" }
}
'Video-note player lifecycle contracts passed.'