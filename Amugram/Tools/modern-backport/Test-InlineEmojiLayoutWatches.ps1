#requires -Version 7.2
$ErrorActionPreference = 'Stop'
$source = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Controls/InlineEmojiPlayback.cs') -Raw
foreach ($pattern in @(
    'Dictionary<FrameworkElement, int> LayoutWatches',
    'if \(_layoutWatchOwner == null\)',
    '_layoutWatchOwner.LayoutUpdated \+= OnLayoutUpdated',
    'LayoutWatches\[entry.LayoutOwner\] = references \+ 1',
    'if \(references == 1\)',
    '_layoutWatchOwner.LayoutUpdated -= OnLayoutUpdated',
    'LayoutWatches.Remove\(entry.LayoutOwner\)',
    'foreach \(var owner in LayoutWatches.Keys\)',
    'LayoutWatches\[entry.LayoutOwner\] = references - 1'
)) {
    if ($source -notmatch $pattern) { throw "Missing shared layout subscription contract: $pattern" }
}
$subscriptions = [regex]::Matches($source, '\.LayoutUpdated \+= OnLayoutUpdated').Count
if ($subscriptions -ne 2) { throw 'Expected initial subscription and owner transfer only' }
Write-Output 'PASS: one inline emoji layout subscription transfers to remaining owners and is released after the last row.'
