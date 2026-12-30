$ErrorActionPreference = 'Stop'
$s = Get-Content -Raw (Join-Path $PSScriptRoot '../../Amugram/Services/TgWsProxyService.cs')
if ($s -notmatch 'CreateLinkedTokenSource\(_cancel.Token\)') { throw 'Missing linked deadline cancellation.' }
if ($s -notmatch '(?s)Task.WhenAny\(_firstResponse.Task, outgoing, incoming, deadline\);\s*deadlineCancellation.Cancel\(\);') { throw 'Deadline must be canceled after first completion.' }
'Proxy deadline cleanup contracts passed.'