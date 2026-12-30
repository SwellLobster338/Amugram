$ErrorActionPreference = 'Stop'
$p = Join-Path $PSScriptRoot '../../Amugram/Controls/Messages/Content/WebPageContent.xaml.cs'
$s = Get-Content $p -Raw
$start = $s.IndexOf('else if (LinkPreview.GetSticker() != null)')
$end = $s.IndexOf('else if (LinkPreview.GetVideo()', $start)
if ($start -lt 0 -or $end -le $start) { throw 'Sticker preview routing missing' }
$block = $s.Substring($start, $end - $start)
$a = $block.IndexOf('IsVideoStickerCompat()')
$b = $block.IndexOf('new VideoStickerContent(message)')
$c = $block.IndexOf('new StickerContent(message)')
if ($a -lt 0 -or $b -le $a -or $c -le $b) { throw 'Video stickers must use the animated video renderer before static fallback' }
Write-Output 'PASS: webpage video sticker previews route to VideoStickerContent.'