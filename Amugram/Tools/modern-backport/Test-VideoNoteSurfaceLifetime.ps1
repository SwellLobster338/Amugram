$ErrorActionPreference = 'Stop'
$source = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Controls/MediaPlayerView.cs') -Raw
foreach ($resource in '_roundVideoVisual', '_roundMaskBrush', '_maskSource', '_videoBrush', '_videoSurface', '_circleMaskSurface') {
    if (!$source.Contains($resource + '?.Dispose()')) {
        throw "Missing explicit disposal of $resource"
    }
}
if ($source -notmatch '(?s)SetElementChildVisual\(_visualHost, null\).*?_roundVideoVisual\?\.Dispose\(\)') {
    throw 'Detach the video visual before closing it.'
}
if ($source -notmatch '(?s)_circleMaskSurface\.LoadCompleted -= CircleMaskLoadCompleted;.*?_circleMaskSurface\?\.Dispose\(\)') {
    throw 'Detach the image completion callback before closing the surface.'
}
Write-Output 'PASS: video-note composition resources are detached and closed.'
