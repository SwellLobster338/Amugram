$ErrorActionPreference = 'Stop'

$sourcePath = Join-Path $PSScriptRoot '../../Amugram/Views/MainPage.xaml.cs'
$resolved = (Resolve-Path $sourcePath).Path
$source = [IO.File]::ReadAllText($resolved)
$pattern = '            var belongsToMain = active\.List is StoryListMain;\r?\n            var isPreviouslyShownReadStory = existing != null && active\.Order == 0;\r?\n\r?\n            if \(!hasStories \|\| !belongsToMain \|\| \(active\.Order == 0 && !isPreviouslyShownReadStory\)\)'
$replacement = "            var belongsToMain = active.List is StoryListMain && active.Order != 0;`r`n`r`n            if (!hasStories || !belongsToMain)"
$updated = [regex]::Replace($source, $pattern, $replacement, [Text.RegularExpressions.RegexOptions]::None, [TimeSpan]::FromSeconds(2))
if ([string]::Equals($updated, $source, [StringComparison]::Ordinal)) { throw 'Stories viewed-visibility change was not found; refusing to alter the file.' }
$source = $updated
[IO.File]::WriteAllText($resolved, $source, [Text.UTF8Encoding]::new($false))
'Rolled back Stories viewed visibility change.'
