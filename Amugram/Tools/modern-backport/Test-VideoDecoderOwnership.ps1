$ErrorActionPreference = 'Stop'
$header = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram.Native/VideoAnimation.h'))
$source = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram.Native/VideoAnimation.cpp'))
if ($source -notmatch 'avcodec_alloc_context3\(dec\)' -or
    $header -notmatch 'avcodec_free_context\(&video_dec_ctx\)' -or
    $header -match 'avcodec_close\(video_dec_ctx\)') {
    throw 'The allocated video codec context must be freed, including on partial initialization failure.'
}
if ($source -notmatch 'ioBuffer\s*=\s*\(unsigned char\*\)av_malloc' -or
    $source -notmatch 'ioContext\s*=\s*avio_alloc_context' -or
    $header -notmatch 'avio_context_free\(&ioContext\);[\s\S]{0,180}ioBuffer\s*=\s*nullptr' -or
    $header -notmatch 'else if \(ioBuffer != nullptr\)[\s\S]{0,220}av_freep\(&ioBuffer\)') {
    throw 'The custom AVIO buffer must be freed exactly once, including when avio_alloc_context fails.'
}
'PASS: video decoder context and custom AVIO buffers have matching cleanup on success and initialization failure.'
