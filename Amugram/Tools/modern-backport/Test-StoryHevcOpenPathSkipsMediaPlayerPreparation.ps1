$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '../../..')).Path
$main = [IO.File]::ReadAllText((Join-Path $root 'Amugram/Amugram/Views/MainPage.xaml.cs'))
$card = [IO.File]::ReadAllText((Join-Path $root 'Amugram/Amugram/Controls/Messages/Content/StoryContent.cs'))
$view = [IO.File]::ReadAllText((Join-Path $root 'Amugram/Amugram/Controls/AnimationView.cs'))
$native = [IO.File]::ReadAllText((Join-Path $root 'Amugram/Amugram.Native/VideoAnimation.cpp'))
foreach ($fragment in @('videoContent.AlternativeVideo', 'originalStoryVideo', 'file = await EnsureStoryFileAsync(storyVideo.Video)',
    'mediaFailed', 'RememberStorySoftwareVideo(videoPath)')) {
    if (!$main.Contains($fragment)) { throw "Missing main story contract: $fragment" }
}
foreach ($fragment in @('videoContent?.AlternativeVideo?.Video', '_storyOriginalVideoFile', 'file = _storyOriginalVideoFile')) {
    if (!$card.Contains($fragment)) { throw "Missing story card contract: $fragment" }
}
if (!$view.Contains('VideoAnimation.LoadFromFileForStory(source, false, false)') -or
    !$native.Contains('skipNonReference && type == AVMEDIA_TYPE_VIDEO && st->codecpar->codec_id == AV_CODEC_ID_HEVC') -or
    !$native.Contains('skip_loop_filter = AVDISCARD_NONREF')) {
    throw 'Mobile story fallback must use the HEVC-only non-reference filter policy.'
}
Write-Output 'PASS: H.264 alternative, original fallback and mobile HEVC decoder policy.'
