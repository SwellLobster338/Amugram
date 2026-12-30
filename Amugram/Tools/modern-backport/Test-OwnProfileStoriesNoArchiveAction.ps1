$ErrorActionPreference = 'Stop'

$path = Join-Path $PSScriptRoot '../../Amugram/Views/Popups/StoryProfilePopup.cs'
$source = [IO.File]::ReadAllText((Resolve-Path $path))
$constructorStart = $source.IndexOf('public StoryProfilePopup(', [StringComparison]::Ordinal)
$constructorEnd = $source.IndexOf('private void UpdateModeLabel()', $constructorStart, [StringComparison]::Ordinal)
if ($constructorStart -lt 0 -or $constructorEnd -lt $constructorStart) {
    throw 'Profile stories popup construction block was not found.'
}
$constructor = $source.Substring($constructorStart, $constructorEnd - $constructorStart)

if ($constructor -notmatch 'if \(own\)\s*\{[^}]*CreateStoryAsync' -or
    $constructor -match 'BackportText348|SwitchArchiveAsync|Symbol\.Clock') {
    throw 'Own profile Stories tab must keep Publish Story but omit the Archive Stories action.'
}
if ($source -notmatch 'GetChatArchivedStories' -or $source -notmatch 'private async Task SwitchArchiveAsync\(\)') {
    throw 'Removing the profile-tab action must not remove story archive loading/navigation behavior.'
}

Write-Output 'Own profile Stories tab archive action removal contract passed.'
