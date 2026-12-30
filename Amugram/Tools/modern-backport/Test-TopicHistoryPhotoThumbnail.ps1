$ErrorActionPreference = 'Stop'

$sourcePath = Join-Path $PSScriptRoot '../../Amugram/Views/Popups/TopicHistoryPopup.cs'
$source = [IO.File]::ReadAllText((Resolve-Path $sourcePath))

if ($source -notmatch 'public ImageSource Thumbnail\s*\{\s*get;\s*set;\s*\}' -or
    $source -notmatch 'public Visibility ThumbnailVisibility\s*\{\s*get;\s*set;\s*\}') {
    throw 'Topic history rows must carry an optional photo thumbnail and its visibility.'
}
if ($source -notmatch "Image Source=\x27\{Binding Thumbnail\}\x27 Visibility=\x27\{Binding ThumbnailVisibility\}\x27") {
    throw 'The topic history template does not display row thumbnails.'
}
if ($source -notmatch 'GetCachedMediaThumbnail\(message\)' -or
    $source -notmatch 'ThumbnailVisibility = thumbnail == null \? Visibility.Collapsed : Visibility.Visible') {
    throw 'Rendered topic history rows are not wired to the cache-only photo preview.'
}
$start = $source.IndexOf('private ImageSource GetCachedMediaThumbnail(')
if ($start -lt 0) { throw 'The cache-only photo thumbnail resolver is missing.' }
$open = $source.IndexOf('{', $start)
$depth = 0
for ($i = $open; $i -lt $source.Length; $i++) {
    if ($source[$i] -eq '{') { $depth++ }
    elseif ($source[$i] -eq '}') { $depth--; if ($depth -eq 0) { $resolver = $source.Substring($start, $i - $start + 1); break } }
}
if ($resolver -notmatch 'message\.Content as MessagePhoto' -or
    $resolver -notmatch 'TdExtensions\.GetThumbnail\(message\)\?\.File' -or
    $resolver -notmatch 'video and animation messages' -or
    $resolver -notmatch '!file\.Local\.IsDownloadingCompleted' -or
    $resolver -notmatch 'string\.IsNullOrEmpty\(file\.Local\.Path\)' -or
    $resolver -match '\bDownloadFile\s*\(') {
    throw 'Photo/video/animation rows must use already-downloaded local thumbnail files and never trigger a download.'
}
if ($source -notmatch 'MessagePhoto \|\| message\.Content is MessageVideo \|\| message\.Content is MessageAnimation') {
    throw 'The existing tap-to-open media interaction must remain available.'
}
if ($source -match '\bis not\b|\?\?=|\busing\s+var\b') { throw 'The change uses syntax newer than C# 7.3.' }
if ($source -notmatch 'Closed \+= \(s, e\) => \{[^}]*_items\.ItemsSource = null;') {
    throw 'Closing topic history must release the row image sources.'
}

'PASS: Topic history photo/video/animation rows use only cached thumbnails; unloaded media stays compact, closing releases image sources, and tap-to-open remains wired.'
