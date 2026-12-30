$ErrorActionPreference = 'Stop'
$managed = Get-Content -Raw (Join-Path $PSScriptRoot '../../Amugram/Controls/AnimationView.cs')
$native = Get-Content -Raw (Join-Path $PSScriptRoot '../../Amugram.Native/VideoAnimation.cpp')
foreach ($fragment in @('UseStoryPlaybackCadence', 'RawPixelsPerViewPixel', 'SizeChanged += OnPlaybackSizeChanged', 'Math.Min(1d, Math.Min(', 'RefreshStoryBitmapSize()', 'GetRenderSize(animation.PixelWidth, animation.PixelHeight)', 'CanvasBitmap.CreateFromBytes(device, initialBuffer, renderSize.Width, renderSize.Height')) {
    if (-not $managed.Contains($fragment)) { throw "Missing story sizing contract $fragment" }
}
foreach ($fragment in @('bitmap->SizeInPixels', 'static_cast<int>(outputWidth)', 'static_cast<int>(outputHeight)', 'sws_getCachedContext')) {
    if (-not $native.Contains($fragment)) { throw "Missing native output sizing contract $fragment" }
}
'Story render size source contracts passed.'
