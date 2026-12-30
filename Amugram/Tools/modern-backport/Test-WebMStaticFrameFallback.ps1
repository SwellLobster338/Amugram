$ErrorActionPreference = 'Stop'
$source = Get-Content -Raw (Join-Path $PSScriptRoot '../../Amugram/Controls/AnimationView.cs')
foreach ($fragment in @('!UseStoryPlaybackCadence && _isLoopingEnabled', 'Volatile.Read(ref _animationPixelWidth) <= 256', 'bitmap.GetPixelBytes()', 'Stopwatch.Frequency * 2', 'Stopwatch.Frequency * 3', '_nativeStickerSecondSampleMatched', 'RequestManagedOpenFallback(_source)', '_nativeStickerSampleTime = 0')) {
    if (-not $source.Contains($fragment)) { throw "Missing static WebM safeguard $fragment" }
}
'Static WebM sampling and fallback contracts passed.'
