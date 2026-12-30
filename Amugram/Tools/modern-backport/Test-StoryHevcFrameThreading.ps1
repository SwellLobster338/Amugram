$ErrorActionPreference = 'Stop'

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..\..')).Path
$nativeCpp = [IO.File]::ReadAllText((Join-Path $repoRoot 'Amugram\Amugram.Native\VideoAnimation.cpp'))
$nativeHeader = [IO.File]::ReadAllText((Join-Path $repoRoot 'Amugram\Amugram.Native\VideoAnimation.h'))
$animationView = [IO.File]::ReadAllText((Join-Path $repoRoot 'Amugram\Amugram\Controls\AnimationView.cs'))

$start = $nativeCpp.IndexOf('static int open_codec_context(', [StringComparison]::Ordinal)
$end = $nativeCpp.IndexOf("`nint VideoAnimation::decode_packet", $start, [StringComparison]::Ordinal)
if ($start -lt 0 -or $end -lt 0) { throw 'Could not isolate native codec-opening path.' }
$openCodec = $nativeCpp.Substring($start, $end - $start)

if (-not $openCodec.Contains('type == AVMEDIA_TYPE_VIDEO && st->codecpar->codec_id == AV_CODEC_ID_HEVC')) {
    throw 'Frame threading must remain scoped to video HEVC.'
}
if (-not $openCodec.Contains('(dec->capabilities & AV_CODEC_CAP_FRAME_THREADS) != 0')) {
    throw 'Frame threading must only be enabled when the selected decoder advertises support.'
}
if (-not $openCodec.Contains('std::min(cpuCount, 4)') -or -not $openCodec.Contains('FF_THREAD_FRAME')) {
    throw 'HEVC thread count must be capped at four CPU cores and use frame threading.'
}
if (-not $openCodec.Contains('avcodec_open2(*dec_ctx, dec, &opts)')) {
    throw 'Decoder threading must be configured before opening the codec.'
}
foreach ($property in @('DecoderThreadCount', 'ActiveDecoderThreadType')) {
    if (-not $nativeHeader.Contains("property int $property")) { throw "Native runtime diagnostic is missing: $property" }
    if (-not $animationView.Contains("ReadDecoderProperty(animation, `"$property`")")) { throw "Story decoder trace does not report $property" }
}
if (-not $animationView.Contains('if (UseStoryPlaybackCadence)')) {
    throw 'Thread diagnostics should only be emitted by the Story playback path.'
}

'PASS: HEVC video opts into supported frame threading (up to four CPU cores) before open; non-HEVC and audio paths remain unchanged; Story traces report configured and active threading. This is a source regression only; it does not prove a native build or device FPS.'
