$ErrorActionPreference = 'Stop'
$sourcePath = Join-Path $PSScriptRoot '../../Amugram/Views/Popups/TopicHistoryPopup.cs'
$source = [IO.File]::ReadAllText((Resolve-Path $sourcePath))

if ($source -notmatch 'public FormattedText Formatted \{ get; set; \}' -or
    $source -notmatch 'TextBlockHelper\.FormattedText=\x27\{Binding Formatted\}\x27') {
    throw 'Topic history rows are not bound to the existing rich text renderer.'
}
if ($source -notmatch 'var caption = message\.Content\.GetCaption\(\);' -or
    $source -notmatch 'Text = kind \+ text,' -or
    $source -notmatch 'Formatted = CreateDisplayText\(kind, caption, text\)') {
    throw 'Caption text/entities or the existing media kind prefix are not wired into rows.'
}
if ($source -notmatch 'if \(!string\.IsNullOrEmpty\(_search\.Text\) && text\.IndexOf\(_search\.Text') {
    throw 'Search must continue to use the plain caption text.'
}
$start = $source.IndexOf('private static FormattedText CreateDisplayText(')
if ($start -lt 0) { throw 'The rich caption display builder is missing.' }
$open = $source.IndexOf('{', $start)
$depth = 0
for ($i = $open; $i -lt $source.Length; $i++) {
    if ($source[$i] -eq '{') { $depth++ }
    elseif ($source[$i] -eq '}') { $depth--; if ($depth -eq 0) { $builder = $source.Substring($start, $i - $start + 1); break } }
}
if ($builder -notmatch 'string\.IsNullOrEmpty\(captionText\)' -or
    $builder -notmatch 'entity\.Type == null' -or
    $builder -notmatch 'entity\.Offset < 0' -or
    $builder -notmatch 'entity\.Offset > captionText\.Length - entity\.Length' -or
    $builder -notmatch 'prefix.*\.Length \+ entity\.Offset' -or
    $builder -notmatch 'TextEntityTypeTextUrl.*TextEntityTypeUrl') {
    throw 'Caption entity bounds, media-prefix offsets, and safe link handling must be preserved.'
}
if ($source -notmatch 'MessagePhoto \|\| message\.Content is MessageVideo \|\| message\.Content is MessageAnimation' -or
    $source -notmatch 'GetCachedMediaThumbnail\(message\)' -or
    $source -notmatch '_items\.ItemsSource = null') {
    throw 'Photo/video/GIF opening, cached thumbnails, or close cleanup regressed.'
}
if ($source -match '\bis not\b|\?\?=|\busing\s+var\b') { throw 'The change uses syntax newer than C# 7.3.' }
'PASS: Topic History uses TDLib caption entities with offset-safe rich rendering, plain-text search, and no live hyperlink navigation inside media rows.'
