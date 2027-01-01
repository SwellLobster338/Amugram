$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '../../..')).Path
$source = [IO.File]::ReadAllText((Join-Path $root 'Amugram/Amugram/Controls/Messages/Content/StoryContent.cs'))
function Get-MethodBody([string]$signature, [string]$next) {
    $start = $source.IndexOf($signature, [StringComparison]::Ordinal)
    if ($start -lt 0) { throw "Missing $signature" }
    $end = $source.IndexOf($next, $start + $signature.Length, [StringComparison]::Ordinal)
    if ($end -lt 0) { throw "Missing $next" }
    $source.Substring($start, $end - $start)
}
$fallback = Get-MethodBody 'private void StartSoftwareStoryFallback()' 'private void StorySoftwareViewer_FirstFrameRendered'
$release = Get-MethodBody 'private void ReleaseDirectStoryPlayer()' 'private void CloseStoryViewer()'
$close = $source.Substring($source.IndexOf('private void CloseStoryViewer()', [StringComparison]::Ordinal))
if ($fallback.IndexOf('_storyDirectPlayer.PlaybackSession.Position') -lt 0 -or
    $fallback.IndexOf('ReleaseDirectStoryPlayer();') -lt $fallback.IndexOf('_storyDirectPlayer.PlaybackSession.Position')) {
    throw 'Fallback must save playback position before releasing the player.'
}
foreach ($fragment in @('MediaOpened -=', 'MediaEnded -=', 'MediaFailed -=', 'player.Source = null',
    'viewer.SetMediaPlayer(null)', 'Children.Remove(viewer)', 'player?.Dispose()', 'source?.Dispose()')) {
    if (!$release.Contains($fragment)) { throw "Missing release step: $fragment" }
}
if (!$close.Contains('ReleaseDirectStoryPlayer();')) { throw 'Close must release the direct player.' }
Write-Output 'PASS: story fallback and close release the direct player and preserve fallback position.'
