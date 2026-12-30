$ErrorActionPreference = 'Stop'

$sourcePath = Join-Path $PSScriptRoot '../../Amugram/Views/MainPage.xaml.cs'
$source = [IO.File]::ReadAllText((Resolve-Path $sourcePath))

function Extract-Block([string]$text, [string]$signature) {
    $start = $text.IndexOf($signature, [StringComparison]::Ordinal)
    if ($start -lt 0) { throw "Production code is missing: $signature" }
    $open = $text.IndexOf('{', $start)
    if ($open -lt 0) { throw "Production block has no opening brace: $signature" }
    $depth = 1
    $index = $open + 1
    while ($index -lt $text.Length -and $depth -gt 0) {
        if ($text[$index] -eq '{') { $depth++ }
        elseif ($text[$index] -eq '}') { $depth-- }
        $index++
    }
    if ($depth -ne 0) { throw "Production block has unbalanced braces: $signature" }
    $text.Substring($start, $index - $start)
}

$method = Extract-Block $source 'private async Task OpenActiveStoryAsync('
$videoPath = Extract-Block $method 'if (isVideo)'

$storageLookup = 'storage = await StorageFile.GetFileFromPathAsync(file.Local.Path);'
$softwareGuard = 'if (!knownSoftwareVideo)'
if (-not $videoPath.Contains($softwareGuard)) {
    throw 'The HEVC software fallback must skip MediaPlayer StorageFile preparation.'
}
$storageBranch = Extract-Block $videoPath $softwareGuard
if (-not $videoPath.Contains($storageLookup)) {
    throw 'The non-software MediaPlayer path must still retrieve StorageFile metadata.'
}
if (-not $storageBranch.Contains($storageLookup)) {
    throw 'StorageFile lookup must remain inside the non-software codec branch.'
}

$sessionGuard = 'if (_activeStoryClosing || sessionVersion != _activeStorySessionVersion)'
$preparationIndex = $videoPath.IndexOf($storageLookup, [StringComparison]::Ordinal)
$sessionIndex = $videoPath.IndexOf($sessionGuard, $preparationIndex, [StringComparison]::Ordinal)
$playerIndex = $videoPath.IndexOf('nextPlayer = new MediaPlayer', [StringComparison]::Ordinal)
if ($sessionIndex -lt 0 -or $playerIndex -lt 0 -or $sessionIndex -gt $playerIndex) {
    throw 'The session-version check must still run after optional MediaPlayer preparation and before player creation.'
}

if (-not $videoPath.Contains('var videoContentType = knownSoftwareVideo ? "software-fallback" : storage.ContentType;')) {
    throw 'Video-open tracing must avoid dereferencing StorageFile on the software fallback path.'
}
if (-not $videoPath.Contains('if (!knownSoftwareVideo)' + "`r`n                    {`r`n                        nextPlayer.Source = MediaSource.CreateFromUri(UriEx.GetLocal(file.Local.Path));")) {
    throw 'The MediaPlayer source must remain disabled for known software-decoded videos.'
}

'PASS: HEVC/software playback skips the unused StorageFile await; other codecs keep it, session validation and source selection remain intact.'
