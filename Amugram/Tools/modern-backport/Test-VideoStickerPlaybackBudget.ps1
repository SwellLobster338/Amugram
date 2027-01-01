$ErrorActionPreference = 'Stop'
$root = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$view = Get-Content (Join-Path $root 'Amugram/Controls/AnimationView.cs') -Raw
$content = Get-Content (Join-Path $root 'Amugram/Controls/Messages/Content/VideoStickerContent.xaml.cs') -Raw
foreach ($pattern in @(
    'UseStickerPlaybackBudget && width > 0 && height > 0',
    'Math.Min\(256d / width, 256d / height\)',
    'UseStickerPlaybackBudget \? LoopThread.Stickers',
    'UseStoryPlaybackCadence \|\| UseStickerPlaybackBudget',
    'version == _videoInvalidatedVersion'
)) { if ($view -notmatch $pattern) { throw "Missing video budget contract: $pattern" } }
foreach ($pattern in @(
    'Player.UseStickerPlaybackBudget = true',
    'Player.IsPlaybackRequested && CanAutoPlay\(\)',
    '_decoderReleased = true;\s*if \(playRequested\) PlayDecoder\(\)',
    'if \(_decoderReleased && _decoderSource != null\)'
)) { if ($content -notmatch $pattern) { throw "Missing deferred binding contract: $pattern" } }
Write-Output 'PASS: video sticker upload budget, 30 Hz cadence, deferred binding and restoration contracts.'
