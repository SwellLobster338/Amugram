$ErrorActionPreference = 'Stop'
$s = Get-Content -Raw (Join-Path $PSScriptRoot '../../Amugram/Views/MiniAppPage.EmojiStatus.cs')
foreach ($text in @('RecordMiniAppEmojiGesture()','HandleMiniAppEmojiStatusAsync','JsonValueType.String','JsonValueType.Number','Math.Truncate','GetUserFullInfo(bot)','CanManageEmojiStatus','ReferenceEquals(origin, _origin)','generation == _navigationGeneration','ContentDialog','LocaleService.Current.Language','Stopwatch.Frequency * 10L')) { if (-not $s.Contains($text)) { throw "Missing $text" } }
if ($s.IndexOf('GetUserFullInfo(bot)') -gt $s.IndexOf('await helper.HandleAsync')) { throw 'Access must be refreshed before handling.' }
if ($s -match 'SetEmojiStatus\(') { throw 'Page must delegate status changes to helper.' }
$page = Get-Content -Raw (Join-Path $PSScriptRoot '../../Amugram/Views/MiniAppPage.cs')
foreach ($text in @('await HandleMiniAppEmojiStatusAsync(type, envelope)', 'RecordMiniAppEmojiGesture();', 'ClearMiniAppEmojiStatus();')) {
    if (-not $page.Contains($text)) { throw "Missing page integration: $text" }
}
if ($s -notmatch 'ClearMiniAppEmojiStatus\(\)[\s\S]*?_emojiService = null') { throw 'Release the page service on close.' }
'Emoji status page contracts passed.'
