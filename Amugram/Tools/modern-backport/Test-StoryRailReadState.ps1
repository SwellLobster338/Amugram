$ErrorActionPreference = 'Stop'
$source = [IO.File]::ReadAllText((Resolve-Path (Join-Path $PSScriptRoot '../../Amugram/Views/MainPage.xaml.cs')))
if ($source -notmatch 'ActiveStories\[index\] = active;' -or
    $source -notmatch 'ActiveStories\.Move\(index, target\)' -or
    $source -notmatch 'existing\.Order != active\.Order' -or
    $source -notmatch 'story\.StoryId > active\.MaxReadStoryId') {
    throw 'Story rail must preserve its position on read-state updates and distinguish unread stories.'
}
Write-Output 'PASS: story rail read-state and ordering source contracts.'
