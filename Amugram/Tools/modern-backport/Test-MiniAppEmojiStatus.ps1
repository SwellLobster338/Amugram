$ErrorActionPreference = 'Stop'
$s = Get-Content -Raw (Join-Path $PSScriptRoot '../../Amugram/Common/MiniAppEmojiStatus.cs')
foreach ($text in @('web_app_request_emoji_status_access','web_app_set_emoji_status','emoji_status_access_requested','emoji_status_failed','ToggleBotCanManageEmojiStatus','SetEmojiStatus(status)','HasRecentGesture()','Stopwatch.Frequency * 10L','confirmAccess()','confirmStatus(id, duration)','now + duration','new EmojiStatusTypeCustomEmoji(id.Value)','customEmojiId == null','customEmojiId != "0"')) { if (-not $s.Contains($text)) { throw "Missing $text" } }
if ($s.IndexOf('!HasRecentGesture()') -gt $s.IndexOf('new ToggleBotCanManageEmojiStatus')) { throw 'Gesture must precede requests.' }
if ($s.IndexOf('await confirmStatus') -gt $s.IndexOf('new SetEmojiStatus')) { throw 'Consent must precede status change.' }
if ($s -notmatch 'var status = id.HasValue .+ : null;') { throw 'Removal must use a null status.' }
'Emoji status source contracts passed.'