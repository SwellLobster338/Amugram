$ErrorActionPreference = 'Stop'
$source = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Controls/InlineEmojiPlayback.cs') -Raw
if ($source -notmatch '(?s)private static void Update\(\).*?Dictionary<DependencyObject, bool> treeVisibility = null;.*?IsTreeVisible\(entry.View, treeVisibility, visibilityPath\)') {
    throw 'Visibility cache must be scoped to a single update pass'
}
if ($source -notmatch '(?s)private static bool IsTreeVisible\(.*?cache.TryGetValue\(current, out visible\).*?element.Visibility != Visibility.Visible \|\| element.Opacity <= 0.*?foreach \(var item in path\) cache\[item\] = visible;') {
    throw 'Ancestor visibility rules or memoization changed'
}
foreach ($callback in @('entry.Play\(\)', 'entry.Pause\(\)', 'entry.ReleaseDecoder\(\)')) {
    if ($source -notmatch "(?s)$callback;.*?treeVisibility\?\.Clear\(\)") {
        throw "Visibility cache must be invalidated after $callback"
    }
}
if ($source -notmatch 'TryIntersect\(clipped, viewport, out clipped\)') {
    throw 'Scroll viewport clipping must remain in effect'
}
Write-Output 'Inline emoji per-pass visibility cache source checks passed.'
