$ErrorActionPreference = 'Stop'
$source = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Controls/PlaybackHeader.xaml.cs') -Raw
foreach ($contract in @('!ReferenceEquals(_playbackService, playbackService)', '_playbackService.MediaFailed -= OnMediaFailed;', '_playbackService.PropertyChanged -= OnCurrentItemChanged;', '_playbackService.PlaybackStateChanged -= OnPlaybackStateChanged;', '_playbackService.PositionChanged -= OnPositionChanged;', '_playbackService.PlaylistChanged -= OnPlaylistChanged;', '_aggregator.Unsubscribe(this);', 'if (!ReferenceEquals(sender, _playbackService)) return;')) {
    if (-not $source.Contains($contract)) { throw "Missing lifetime contract: $contract" }
}
'Playback header service lifetime source contracts passed.'
