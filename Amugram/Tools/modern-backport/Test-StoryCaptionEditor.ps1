$ErrorActionPreference = 'Stop'
$s = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Views/Popups/StoryManagementPopup.cs') -Raw
foreach ($fragment in @('new FormattedTextBox', 'caption.SetText(story.Caption)', 'caption.GetFormattedText()', 'GetOption("story_caption_length_max")', 'GetOption("can_use_text_entities_in_story_caption")', 'new EditStory(story.PosterChatId, story.Id, null, null, value)', 'result is Ok')) {
 if (!$s.Contains($fragment)) { throw "Missing $fragment" }
}
Write-Output 'PASS: story caption editor source contract'
