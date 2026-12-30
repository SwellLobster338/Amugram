$ErrorActionPreference = 'Stop'

$sourcePath = Join-Path $PSScriptRoot '../../Amugram/Views/MainPage.xaml.cs'
$source = [IO.File]::ReadAllText((Resolve-Path $sourcePath))
$start = $source.IndexOf('private void UpdateActiveStories(ChatActiveStories active)', [StringComparison]::Ordinal)
if ($start -lt 0) { throw 'Main Stories active-list update method is missing.' }
$end = $source.IndexOf('private void SetStoriesExpanded(bool expanded)', $start, [StringComparison]::Ordinal)
if ($end -lt 0) { throw 'Main Stories active-list update method boundary is missing.' }
$method = $source.Substring($start, $end - $start)

if (-not $method.Contains('var belongsToMain = active.List is StoryListMain;')) {
    throw 'Read-state order zero must not make an active StoryListMain entry leave the Stories rail.'
}
if (-not $method.Contains('if (!hasStories || !belongsToMain)')) {
    throw 'Keep nonempty active StoryListMain entries, including order-zero read stories; filter empty/expired and other-list entries.'
}
if (-not $method.Contains('ActiveStories.Remove(existing);') -or
    -not $method.Contains('while (insert < ActiveStories.Count && ActiveStories[insert].Order > active.Order)')) {
    throw 'Retained read stories must still be reinserted at the end of the ordered rail.'
}

$tap = $source.Substring($source.IndexOf('private async void StoriesStrip_ItemClick', [StringComparison]::Ordinal))
if (-not $tap.Contains('FirstOrDefault(story => story.StoryId > active.MaxReadStoryId)') -or
    -not $tap.Contains('?? active.Stories.FirstOrDefault()')) {
    throw 'Story tap must still prefer unread stories then fall back to the first read story.'
}

$popupPath = Join-Path $PSScriptRoot '../../Amugram/Views/Popups/ModernListsPopup.cs'
$popup = [IO.File]::ReadAllText((Resolve-Path $popupPath))
$renderStart = $popup.IndexOf('private void Render()', [StringComparison]::Ordinal)
if ($renderStart -lt 0) { throw 'Modern Stories list renderer is missing.' }
$storiesList = $popup.Substring($popup.IndexOf('case ModernListKind.Stories:', $renderStart, [StringComparison]::Ordinal))
$storiesList = $storiesList.Substring(0, $storiesList.IndexOf('case ModernListKind.DirectMessages:', [StringComparison]::Ordinal))
if (-not $storiesList.Contains('x.List is StoryListMain') -or $storiesList.Contains('x.Order != 0')) {
    throw 'Main Stories list must include cached read items at order zero while staying scoped to StoryListMain.'
}

'PASS: nonempty StoryListMain items with Order == 0 remain in the rail/list; empty and other-list entries stay filtered, and tapping still prefers unread then falls back to read.'
