$ErrorActionPreference = 'Stop'

$sourcePath = Join-Path $PSScriptRoot '../../Amugram/Views/MainPage.xaml.cs'
if (-not (Test-Path -LiteralPath $sourcePath)) { throw "Missing MainPage source: $sourcePath" }
$source = [IO.File]::ReadAllText((Resolve-Path $sourcePath))

function Get-MethodBody([string]$Text, [string]$Signature) {
    $start = $Text.IndexOf($Signature, [StringComparison]::Ordinal)
    if ($start -lt 0) { throw "Could not find method '$Signature'." }
    $open = $Text.IndexOf('{', $start)
    if ($open -lt 0) { throw "Could not find method body for '$Signature'." }
    $depth = 0
    for ($index = $open; $index -lt $Text.Length; $index++) {
        if ($Text[$index] -eq '{') { $depth++ }
        elseif ($Text[$index] -eq '}') {
            $depth--
            if ($depth -eq 0) { return $Text.Substring($open, $index - $open + 1) }
        }
    }
    throw "Unclosed method body for '$Signature'."
}

function Get-BracedBlock([string]$Text, [int]$Start) {
    $open = $Text.IndexOf('{', $Start)
    if ($open -lt 0) { throw 'Could not find conditional block body.' }
    $depth = 0
    for ($index = $open; $index -lt $Text.Length; $index++) {
        if ($Text[$index] -eq '{') { $depth++ }
        elseif ($Text[$index] -eq '}') {
            $depth--
            if ($depth -eq 0) { return $Text.Substring($Start, $index - $Start + 1) }
        }
    }
    throw 'Unclosed conditional block.'
}

$openStory = Get-MethodBody $source 'private async Task OpenActiveStoryAsync('
$requests = [regex]::Matches($openStory, 'new\s+GetStory\s*\(\s*chatId\s*,\s*storyId\s*,\s*(true|false)\s*\)')
if ($requests.Count -ne 2) {
    throw "OpenActiveStoryAsync must make one cache-first GetStory request and one conditional network fallback; found $($requests.Count)."
}
if ($requests[0].Groups[1].Value -ne 'true') {
    throw 'The first story request must use GetStory(chatId, storyId, true) to prefer cached data.'
}
if ($requests[1].Groups[1].Value -ne 'false') {
    throw 'The fallback story request must use GetStory(chatId, storyId, false).'
}

$fallbackAt = $requests[1].Index
$conditionalAt = $openStory.LastIndexOf('if (', $fallbackAt, [StringComparison]::Ordinal)
if ($conditionalAt -lt 0) { throw 'The network fallback must be guarded by an Error/null response check.' }
$fallbackBlock = Get-BracedBlock $openStory $conditionalAt
if ($fallbackBlock.IndexOf($requests[1].Value, [StringComparison]::Ordinal) -lt 0) {
    throw 'The non-cache story request must be inside the Error/null fallback branch.'
}
$conditionHeader = $openStory.Substring($conditionalAt, $openStory.IndexOf('{', $conditionalAt) - $conditionalAt)
if ($conditionHeader -notmatch '(?i)Error' -and $conditionHeader -notmatch '==\s*null|is\s+null') {
    throw 'The fallback condition must check that the cached request returned Error or null.'
}
if ($requests[0].Index -ge $conditionalAt) {
    throw 'The cached request must occur before the Error/null fallback branch.'
}

if (-not $openStory.Contains('var sessionVersion = _activeStorySessionVersion;')) {
    throw 'Opening a story must capture the active session generation.'
}
$visualAt = $openStory.IndexOf('nextPopup = new Popup', [StringComparison]::Ordinal)
if ($visualAt -lt 0) { throw 'Could not find the story popup visualization/commit point.' }
$preVisual = $openStory.Substring(0, $visualAt)
if (-not [regex]::IsMatch($preVisual, '_activeStoryClosing\s*\|\|\s*sessionVersion\s*!=\s*_activeStorySessionVersion')) {
    throw 'The captured session generation must still be checked before story media is visualized.'
}

Write-Output 'PASS: main-page story opening requests cache first, falls back to network only for Error/null, and checks session generation before visualization.'
