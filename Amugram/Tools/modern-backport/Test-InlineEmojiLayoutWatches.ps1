#requires -Version 7.2
$ErrorActionPreference = 'Stop'
$source = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Controls/InlineEmojiPlayback.cs') -Raw
foreach ($pattern in @(
    'Dictionary<FrameworkElement, LayoutWatch>',
    'if \(!LayoutWatches.TryGetValue\(entry.LayoutOwner, out var watch\)\)',
    'entry.LayoutOwner.LayoutUpdated \+= watch.Handler',
    'watch.References\+\+',
    'if \(--watch.References == 0\)',
    'entry.LayoutOwner.LayoutUpdated -= watch.Handler',
    'LayoutWatches.Remove\(entry.LayoutOwner\)'
)) {
    if ($source -notmatch $pattern) { throw "Missing shared layout subscription contract: $pattern" }
}
Write-Output 'PASS: inline emoji layout callbacks are shared per owner and released after the last row.'
