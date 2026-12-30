$ErrorActionPreference = 'Stop'

$sourcePath = Join-Path $PSScriptRoot '../../Amugram/Controls/MediaPlayerView.cs'
$assetPath = Join-Path $PSScriptRoot '../../Amugram/Assets/VideoNoteCircleMask.png'
$projectPath = Join-Path $PSScriptRoot '../../Amugram/Amugram.csproj'
$source = [IO.File]::ReadAllText((Resolve-Path $sourcePath))
$project = [IO.File]::ReadAllText((Resolve-Path $projectPath))

foreach ($required in @(
    'MediaPlayer.GetSurface(compositor)',
    'CreateSurfaceBrush(_videoSurface.CompositionSurface)',
    'CreateMaskBrush()',
    'SetElementChildVisual(host, _roundVideoVisual)',
    'IsVideoNoteHost(host.Tag)',
    'SetElementChildVisual(_visualHost, null)',
    'ReleaseRoundVideoSurface()')) {
    if (-not $source.Contains($required)) { throw "Circular video-note composition path is missing: $required" }
}
if ($source -match 'EllipseGeometry|CompositionGeometricClip') {
    throw 'The playback renderer must not depend on unavailable 15063 geometry clips.'
}
if (-not (Test-Path -LiteralPath $assetPath) -or $project -notmatch 'Content Include="Assets\\VideoNoteCircleMask\.png"') {
    throw 'The circle alpha mask must be included in the application package.'
}

Add-Type -AssemblyName System.Drawing
$bitmap = [System.Drawing.Bitmap]::new((Resolve-Path $assetPath).Path)
try {
    if ($bitmap.GetPixel(100, 100).A -lt 240 -or $bitmap.GetPixel(0, 0).A -gt 16) {
        throw 'Video-note mask must be opaque in the center and transparent at the corners.'
    }
}
finally { $bitmap.Dispose() }

Write-Output 'PASS: video-note playback uses MediaPlayerSurface + alpha CompositionMaskBrush only for video notes; surface is detached/disposed and packaged circle mask has transparent corners.'
