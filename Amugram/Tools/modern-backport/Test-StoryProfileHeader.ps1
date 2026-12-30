$ErrorActionPreference = 'Stop'
$path = Join-Path $PSScriptRoot '../../Amugram/Views/Popups/StoryProfilePopup.cs'
$source = [IO.File]::ReadAllText((Resolve-Path $path))
if ($source -match '_modeLabel|Additional\.BackportText35[45]') {
    throw 'Story profile repeats the mode as a separate explanatory row.'
}
foreach ($required in @('UseDesktopStoryTemplate()', 'CreateStoryAsync', 'GetChatPostedToChatPageStories')) {
    if (-not $source.Contains($required)) { throw "Missing story profile behavior: $required" }
}
'PASS: Story profile has no redundant mode row and retains story actions and loading.'
