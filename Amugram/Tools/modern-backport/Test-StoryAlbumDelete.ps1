$ErrorActionPreference = 'Stop'
$s = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Views/Popups/StoryProfilePopup.cs') -Raw
foreach ($pattern in @('new DeleteStoryAlbum\(_chatId, album.Id\)', 'confirm.ShowQueuedAsync\(\) != ContentDialogResult.Primary', 'result is Ok', 'Panel.Children.Remove\(button\)')) {
    if ($s -notmatch $pattern) { throw "Missing $pattern" }
}
Write-Output 'PASS: story album deletion'
