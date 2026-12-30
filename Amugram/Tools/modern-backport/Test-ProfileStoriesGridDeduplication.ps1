$ErrorActionPreference = 'Stop'

$sourcePath = Join-Path $PSScriptRoot '../../Amugram/Views/Popups/ProfileStoriesGrid.cs'
$source = [IO.File]::ReadAllText((Resolve-Path $sourcePath))

if (-not $source.Contains('private readonly HashSet<int> _storyIds = new HashSet<int>();')) {
    throw 'Profile story grid must keep an O(1) story ID index across pages.'
}
if (-not $source.Contains('if (_storyIds.Contains(story.Id)) continue;') -or
    -not $source.Contains('_storyIds.Add(story.Id);')) {
    throw 'Story pages must check/add IDs through the index instead of scanning every tile.'
}
if (-not $source.Contains('DownloadPriority = 32,')) {
    throw 'Story archive previews must use TDLib maximum priority so they download ahead of lower-priority files.'
}
if ($source.Contains('Tiles.Any(x => ((Story)x.Item).Id == story.Id)')) {
    throw 'Per-story duplicate detection must not linearly scan all loaded tiles.'
}
if (-not $source.Contains('Tiles.Clear(); _storyIds.Clear();')) {
    throw 'Refreshing posted stories must clear the tile list and the matching ID index.'
}
if ([regex]::Matches($source, [regex]::Escape('_storyIds.Remove(story.Id);')).Count -ne 2) {
    throw 'The ID index must be updated both when a story is removed from profile and when deleted.'
}

'PASS: ProfileStoriesGrid uses an indexed story ID set for paging and keeps it synchronized with refresh, profile removal, and deletion.'
