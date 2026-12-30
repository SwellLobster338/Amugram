$ErrorActionPreference = 'Stop'
$source = Get-Content -Raw (Join-Path $PSScriptRoot '../../Amugram/Common/AnimatedRepeaterHandler.cs')
foreach ($fragment in @('isVideo = viewModel.IsVideo', 'isVideo = sticker.IsVideoStickerCompat()', 'isVideo = cover?.IsVideoStickerCompat() ?? false', 'if (data.IsVideo)', 'new AnimationView', 'new LottieView(false)', 'file?.Local == null')) {
    if (-not $source.Contains($fragment)) { throw "Missing sticker renderer contract $fragment" }
}
'Repeater sticker renderer contracts passed.'
