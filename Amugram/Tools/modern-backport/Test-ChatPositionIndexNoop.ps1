$ErrorActionPreference = 'Stop'
$source = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Services/ProtoService.ChatList.cs') -Raw
$start = $source.IndexOf('private void SetChatPositions(')
$end = $source.IndexOf('public Chats PeekChatList(', $start)
$body = $source.Substring($start, $end - $start)
foreach ($token in @('indexed[i].Order != position.Order', 'indexed[i].ListId != position.List.ToId()', 'if (unchanged && i == indexed.Count)', 'chat.Positions = positions;', '_chatList[item.ListId].Remove(item)')) { if (-not $body.Contains($token)) { throw "Missing $token" } }
if ($body.IndexOf('if (unchanged && i == indexed.Count)') -gt $body.IndexOf('_chatList[item.ListId].Remove(item)')) { throw 'No-op must precede index mutation' }
'Chat position index contract passed'