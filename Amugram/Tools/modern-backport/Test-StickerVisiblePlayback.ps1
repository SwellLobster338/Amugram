$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../../Amugram'
$chat = Get-Content (Join-Path $root 'Views/ChatView.Bubbles.xaml.cs') -Raw
$lottie = Get-Content (Join-Path $root 'Controls/LottieView.cs') -Raw
$video = Get-Content (Join-Path $root 'Controls/AnimationView.cs') -Raw
foreach ($view in $lottie, $video) {
    if ($view -notmatch 'IsPlaybackRequested => _subscribed \|\| _shouldPlay') { throw 'Pending playback is not tracked' }
}
if ($chat -notmatch 'lottie.IsLoopingEnabled && !lottie.IsPlaybackRequested' -or
    $chat -notmatch 'video.IsLoopingEnabled && !video.IsPlaybackRequested') { throw 'Visible looping players cannot resume' }
if ($lottie -notmatch '_shouldPlay = _shouldPlay \|\| _subscribed;\s*Subscribe\(false\);\s*_hasRenderedFrame') { throw 'TGS source change loses playback intent' }
if ($chat -notmatch 'var panel = media\?\.Child') { throw 'Unrealized message container is unsafe' }
'PASS: visible sticker playback recovery and source lifecycle.'
