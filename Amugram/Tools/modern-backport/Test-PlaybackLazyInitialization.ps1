$ErrorActionPreference = 'Stop'
$source = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Services/PlaybackService.cs'))
$constructor = $source.Substring($source.IndexOf('public PlaybackService('), $source.IndexOf('private void EnsurePlayer()') - $source.IndexOf('public PlaybackService('))
$initializer = $source.Substring($source.IndexOf('private void EnsurePlayer()'), $source.IndexOf('#region SystemMediaTransportControls') - $source.IndexOf('private void EnsurePlayer()'))
if ($constructor -match 'new MediaPlayer|CreateWatcher|EnsurePlayer\(') { throw 'Playback resources created at startup' }
foreach ($required in 'new MediaPlayer\(', 'ButtonPressed \+=', 'PlaybackStateChanged \+=', 'PositionChanged \+=', 'MediaFailed \+=', 'MediaEnded \+=', 'SourceChanged \+=', '_watcher\.Start\(') {
    if ($initializer -notmatch $required) { throw "Missing playback initialization: $required" }
}
foreach ($signature in 'public void Enqueue\(IList<Message>', 'public Guid EnqueueProfileAudio\(', 'public void Enqueue\(Message') {
    $start = [regex]::Match($source, $signature)
    if (!$start.Success) { throw "Missing enqueue path: $signature" }
    $next = $source.IndexOf('EnsurePlayer();', $start.Index)
    if ($next -lt 0 -or $next -gt ($start.Index + 1200)) { throw "No initialization in enqueue path: $signature" }
}
if ($source -notmatch 'if \(_transport == null\) return;' -or
    $source -notmatch 'if \(_proximityRequested && _displayController == null\)' -or
    $source -notmatch 'get => _mediaPlayer\?\.Volume \?\? _settingsService\.VolumeLevel') {
    throw 'Missing deferred transport, sensor, or volume handling'
}
Write-Host 'PASS: playback resources deferred until enqueue; transport and late sensor handling retained'
