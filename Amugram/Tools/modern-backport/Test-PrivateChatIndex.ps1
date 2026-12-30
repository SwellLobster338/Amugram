$ErrorActionPreference = 'Stop'
$source = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Services/ProtoService.cs') -Raw
$start = $source.IndexOf('public bool TryGetChatFromUser(')
$end = $source.IndexOf('public bool TryGetChatFromSecret(', $start)
$body = $source.Substring($start, $end - $start)
if ($body -notmatch '_privateChatByUser.TryGetValue' -or $body -notmatch '#if MOCKUP[\s\S]*_chats.Values.FirstOrDefault[\s\S]*#endif') { throw 'Private chat lookup must use index outside mock mode' }
foreach ($token in @('_privateChatByUser.Clear()', '_privateChatByUser[privatePeer.UserId] = updateNewChat.Chat.Id', 'Remove(' + 'new KeyValuePair<long, long>(oldPeer.UserId, oldChat.Id))')) { if (-not $source.Contains($token)) { throw "Missing $token" } }
'Private chat index contract passed'