$ErrorActionPreference = 'Stop'
$root = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$source = Get-Content (Join-Path $root 'Amugram/Controls/AnimationView.cs') -Raw
foreach ($pattern in @(
    'displayWidth = Math.Min\(displayWidth, portrait \? 540 : 960\)',
    'displayHeight = Math.Min\(displayHeight, portrait \? 960 : 540\)',
    'if \(UseStoryPlaybackCadence\) Interlocked.Increment\(ref _storyFrameVersion\)',
    'if \(version == _storyInvalidatedVersion\) return',
    'managedBitmap.SetPixelBytes\(pixels\)'
)) {
    if ($source -notmatch $pattern) { throw "Missing story rendering contract: $pattern" }
}
Write-Output 'PASS: mobile story upload budget and changed-frame invalidation contracts.'
