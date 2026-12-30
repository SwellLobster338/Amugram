$ErrorActionPreference = 'Stop'
$source = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Services/SessionService.cs') -Raw
$start = $source.IndexOf('public void Handle(UpdateAuthorizationState update)')
$end = $source.IndexOf('public void Handle(UpdateConnectionState update)', $start)
$body = $source.Substring($start, $end - $start)
if ($body -match 'ProtoService\.Send\(new Destroy\(\)\)') { throw 'Inactive login destroys TDLib client' }
if ($body -notmatch 'if \(_loggingOut\)[\s\S]*_lifetimeService\.Destroy\(this\)') { throw 'Explicit logout cleanup missing' }
if ($body -notmatch '_continueOnLogOut[\s\S]*ContinueOnLogOut\(\)') { throw 'Login continuation missing' }
'Pending login session preservation contract passed'