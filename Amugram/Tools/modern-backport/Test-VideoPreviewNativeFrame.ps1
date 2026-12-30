#requires -Version 7.2
$ErrorActionPreference = 'Stop'
$source = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Views/ChatView.xaml.cs') -Raw
foreach ($required in @(
    'await capture.GetPreviewFrameAsync()',
    'frame.SoftwareBitmap',
    'SoftwareBitmap.CreateCopyFromSurfaceAsync(frame.Direct3DSurface)',
    'SoftwareBitmap.Convert(bitmap, BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied)',
    'generation != _liveVideoPreviewGeneration',
    'converted?.Dispose(); copied?.Dispose();'
)) {
    if (!$source.Contains($required)) { throw "Missing native preview frame safeguard: $required" }
}
Write-Output 'PASS: native preview frame source contract.'
