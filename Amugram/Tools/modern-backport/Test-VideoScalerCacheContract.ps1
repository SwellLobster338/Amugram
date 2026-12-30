$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../../Amugram.Native'
$header = Get-Content -Raw (Join-Path $root 'VideoAnimation.h')
$source = Get-Content -Raw (Join-Path $root 'VideoAnimation.cpp')
foreach ($key in @('swsSourceWidth','swsSourceHeight','swsSourceFormat','swsOutputWidth','swsOutputHeight')) {
    if (!$header.Contains($key) -or !$source.Contains("info->$key !=") -or !$source.Contains("info->$key =")) {
        throw "Missing scaler cache contract: $key"
    }
}
if (!$source.Contains('if (!info->sws_ctx ||') -or !$source.Contains('SWS_BILINEAR')) {
    throw 'Scaler initialization or quality contract missing.'
}
Write-Output 'PASS: scaler cache keys, initialization and quality contract.'
