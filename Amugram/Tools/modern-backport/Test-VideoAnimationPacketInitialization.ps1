$ErrorActionPreference = 'Stop'

$sourcePath = Join-Path $PSScriptRoot '../../Amugram.Native/VideoAnimation.cpp'
$source = [IO.File]::ReadAllText((Resolve-Path -LiteralPath $sourcePath))

function Require([bool]$condition, [string]$message) {
    if (-not $condition) { throw $message }
}

$signature = 'VideoAnimation::VideoAnimation()'
$start = $source.IndexOf($signature, [StringComparison]::Ordinal)
Require ($start -ge 0) 'Missing VideoAnimation constructor.'
$open = $source.IndexOf('{', $start)
$depth = 0
$constructor = $null
for ($i = $open; $i -lt $source.Length; $i++) {
    if ($source[$i] -eq '{') { $depth++ }
    elseif ($source[$i] -eq '}') {
        $depth--
        if ($depth -eq 0) {
            $constructor = $source.Substring($start, $i - $start + 1)
            break
        }
    }
}
Require ($null -ne $constructor) 'Unbalanced VideoAnimation constructor.'

Require ($constructor -match 'memset\s*\(\s*&pkt\s*,\s*0\s*,\s*sizeof\s*\(\s*pkt\s*\)\s*\)') 'AVPacket must be zero-initialized before field defaults are set.'
Require ($constructor -notmatch '\bav_init_packet\s*\(') 'Do not call deprecated av_init_packet; it fails the v141 build with FFmpeg 4.4 headers.'
foreach ($field in @('pts', 'dts')) {
    Require ($constructor -match "pkt\.$field\s*=\s*AV_NOPTS_VALUE\s*;") "AVPacket.$field must use AV_NOPTS_VALUE, matching FFmpeg 4.4 av_init_packet defaults."
}
foreach ($assignment in @(
    'pkt.stream_index\s*=\s*-1\s*;',
    'pkt.pos\s*=\s*-1\s*;'
)) {
    Require ($constructor -match $assignment) "Missing FFmpeg AVPacket non-zero default: $assignment"
}
foreach ($zeroInitializedField in @('buf', 'data', 'size', 'flags', 'side_data', 'side_data_elems', 'duration')) {
    Require ($constructor -notmatch "pkt\.$zeroInitializedField\s*=") "AVPacket.$zeroInitializedField should retain its zero-initialized FFmpeg default."
}

Write-Output 'PASS: VideoAnimation initializes FFmpeg 4.4 AVPacket defaults without deprecated av_init_packet.'
