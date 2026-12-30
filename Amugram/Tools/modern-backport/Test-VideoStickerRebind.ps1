$ErrorActionPreference = 'Stop'
$source = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Controls/Messages/Content/VideoStickerContent.xaml.cs') -Raw
if ($source -notmatch 'if \(!_decoderReleased && !Equals\(Player.Source, source\)\)\s*\{\s*Player.Source = source;') { throw 'Repeated file updates may reopen the decoder' }
if ($source -notmatch 'if \(CanAutoPlay\(\)\) InlineEmojiPlayback.Refresh\(\);\s*else Player.Pause\(\);') { throw 'Sticker autoplay must be coordinated with visibility and the decoder cap' }
if ($source -notmatch 'InlineEmojiPlayback.Attach\(Player, PlayDecoder, Player.Pause, stickerPlayback: true,\s*canPlay: CanAutoPlay, releaseDecoder: ReleaseVideoDecoder\)') { throw 'Video sticker player is not registered with bounded visible playback' }
$source = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Controls/Messages/Content/VideoStickerContent.xaml.cs') -Raw
if ($source -notmatch 'releaseDecoder: ReleaseVideoDecoder' -or $source -notmatch 'Player.Source = null;' -or $source -notmatch 'Player.Source = _decoderSource;') { throw 'Offscreen WebM decoder release/recreation is not wired to the source cache' }
$playback = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Controls/InlineEmojiPlayback.cs') -Raw
if ($playback -notmatch 'MaxConcurrentStickerPlayers = 2' -or $playback -notmatch 'visibleStickerCount >= MaxConcurrentStickerPlayers' -or $playback -notmatch 'DecoderReleaseDelay = TimeSpan.FromSeconds\(3\)') { throw 'Visible sticker cap or delayed decoder release is missing' }
'PASS: video sticker source rebind and autoplay contract.'
