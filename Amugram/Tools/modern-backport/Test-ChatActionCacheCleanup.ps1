$ErrorActionPreference = 'Stop'
$source = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Services/ProtoService.cs') -Raw
$start = $source.IndexOf('update is UpdateChatAction updateUserChatAction')
$end = $source.IndexOf('update is UpdateUserFullInfo', $start)
$body = $source.Substring($start, $end - $start)
foreach ($token in @('lock (_chatActions)', 'Action is ChatActionCancel', '_chatActions.TryGetValue', 'actions.IsEmpty', '_chatActions.TryRemove', '_chatActions.GetOrAdd')) { if (-not $body.Contains($token)) { throw "Missing $token" } }
if ($body.IndexOf('Action is ChatActionCancel') -gt $body.IndexOf('_chatActions.GetOrAdd')) { throw 'Cancel must not allocate a dictionary' }
'Chat action cache cleanup contract passed'