$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../../Amugram'
$view = Get-Content (Join-Path $root 'Controls/LottieView.cs') -Raw
$sticker = Get-Content (Join-Path $root 'Controls/Messages/Content/AnimatedStickerContent.xaml.cs') -Raw
if ([regex]::Matches($view, 'ReferenceEquals\(_animation, animation\) && !_isLoopingEnabled\) Subscribe\(false\)').Count -ne 2) { throw 'Deferred stop can affect a new animation' }
if ($view -notmatch 'public void Pause\(\)\s*\{\s*_shouldPlay = false;') { throw 'Pending play survives pause' }
if ($sticker -notmatch 'if \(!_decoderReleased && !Equals\(Player.Source, source\)\) Player.Source = source;') { throw 'Repeated file updates may rebind TGS' }
if ($sticker -notmatch 'if \(CanAutoPlay\(\)\) InlineEmojiPlayback.Refresh\(\);\s*else Player.Pause\(\);') { throw 'Sticker autoplay must be coordinated with visibility and the decoder cap' }
if ($sticker -notmatch 'InlineEmojiPlayback.Attach\(Player, PlayDecoder, Player.Pause, stickerPlayback: true,\s*canPlay: CanAutoPlay, releaseDecoder: ReleaseAnimationDecoder\)') { throw 'Animated sticker player is not registered with bounded visible playback' }
'PASS: animated sticker playback lifecycle contract.'
