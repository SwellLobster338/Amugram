$ErrorActionPreference = 'Stop'
$source = Get-Content -Raw (Join-Path $PSScriptRoot '../../Amugram/Controls/MediaPlayerView.cs')
foreach ($code in @('video-note.mask.no_player','video-note.mask.attached','video-note.mask.unavailable')) {
    if ([regex]::Matches($source, [regex]::Escape('"' + $code + '"')).Count -ne 1) { throw "Missing or duplicate code $code" }
}
if ($source -notmatch 'Interlocked\.CompareExchange\(ref _roundMaskDiagnostics' -or
    $source -notmatch '\(previous & bit\) != 0' -or
    $source -notmatch 'StartupDiagnostics\.Trace\(code\)') { throw 'Diagnostics must be bounded by code.' }
if ($source -match 'video-note composition mask unavailable type=') { throw 'Dynamic exception details must not be logged.' }
foreach ($fragment in @('LoadCompleted += CircleMaskLoadCompleted', 'args.Status != LoadedImageSourceLoadStatus.Success', 'video-note.mask.load_failed', 'LoadCompleted -= CircleMaskLoadCompleted')) {
    if (-not $source.Contains($fragment)) { throw "Missing mask load contract $fragment" }
}
$callback = $source.Substring($source.IndexOf('private void CircleMaskLoadCompleted'), $source.IndexOf('private static bool IsVideoNoteHost') - $source.IndexOf('private void CircleMaskLoadCompleted'))
if (-not $callback.Contains('Opacity = 0') -or -not $callback.Contains('ReleaseRoundVideoSurface()')) { throw 'Mask must await successful loading and release on failure.' }
'Video-note mask diagnostic contracts passed.'
