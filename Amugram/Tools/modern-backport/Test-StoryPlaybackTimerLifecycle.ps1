$ErrorActionPreference = 'Stop'

$sourcePath = Join-Path $PSScriptRoot '../../Amugram/Controls/Messages/Content/StoryContent.cs'
if (-not (Test-Path -LiteralPath $sourcePath)) { throw "Missing StoryContent source: $sourcePath" }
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

$mediaOpened = Get-MethodBody $source 'private void StoryViewer_MediaOpened('
$toggle = Get-MethodBody $source 'private void StoryPlayPause_Click('
$close = Get-MethodBody $source 'private void CloseStoryViewer('

if (-not $mediaOpened.Contains('_storyPositionTimer.Start();')) {
    throw 'The position timer must start after media opens.'
}
if (-not $toggle.Contains('UpdateStoryPosition();') -or
    -not $toggle.Contains('_storyPositionTimer?.Stop();') -or
    -not $toggle.Contains('_storyPositionTimer?.Start();')) {
    throw 'Pause must refresh the final position and stop polling; resume must restart polling for both native and software playback.'
}
if (-not $close.Contains('_storyPositionTimer.Stop();')) {
    throw 'Closing the story viewer must stop the position timer.'
}

Write-Output 'PASS: Story position polling runs during playback, stops on pause/close, and resumes with playback.'
