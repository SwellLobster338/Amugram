$ErrorActionPreference = 'Stop'
$s = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Views/Popups/StoryManagementPopup.cs') -Raw
foreach ($fragment in @('story.Content is StoryContentVideo', 'new StoryCoverEditor(service, story)', 'new EditStoryCover(story.PosterChatId, story.Id, _position.Value)', 'MediaClip.CreateFromFileAsync(storage)', 'GetThumbnailAsync(', '_retry.Visibility = Visibility.Visible', 'version != _version')) {
 if (!$s.Contains($fragment)) { throw "Missing $fragment" }
}
Write-Output 'PASS: story cover editor source contract'
