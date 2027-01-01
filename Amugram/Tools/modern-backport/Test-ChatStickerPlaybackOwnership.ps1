$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../../Amugram'
$chat = Get-Content (Join-Path $root 'Views/ChatView.Bubbles.xaml.cs') -Raw
$animated = Get-Content (Join-Path $root 'Controls/Messages/Content/AnimatedStickerContent.xaml.cs') -Raw
$video = Get-Content (Join-Path $root 'Controls/Messages/Content/VideoStickerContent.xaml.cs') -Raw
$start = $chat.IndexOf('public void PlayStickers(')
if ($start -lt 0) { throw 'Missing legacy sticker playback' }
$body = $chat.Substring($start)
$skip = $body.IndexOf('message.Content is MessageSticker || message.Content is MessageAnimatedEmoji')
$legacy = $body.IndexOf('var animation = message.IsAnimatedStickerDownloadCompleted();')
if ($skip -lt 0 -or $legacy -le $skip -or $body -notmatch 'message\.Content is MessageDice dice') {
    throw 'Managed stickers must bypass legacy playback without removing dice handling'
}
foreach ($source in @($animated, $video)) {
    if ($source -notmatch 'InlineEmojiPlayback\.Attach\(Player,[\s\S]{0,180}stickerPlayback: true') {
        throw 'Sticker control no longer registers with the shared playback budget'
    }
}
'PASS: sticker controls retain one playback owner and dice retain their legacy path.'
