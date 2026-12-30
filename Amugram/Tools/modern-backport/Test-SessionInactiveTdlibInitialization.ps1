$ErrorActionPreference = 'Stop'
$repoRoot = (Resolve-Path "$PSScriptRoot\..\..\..").Path
$source = [IO.File]::ReadAllText("$repoRoot\Amugram\Amugram\Services\SessionService.cs")

$helperStart = $source.IndexOf('        private void SetOfflineIfReady(')
$helperEnd = $source.IndexOf('        public void Handle(UpdateUser update)', $helperStart)
if ($helperStart -lt 0 -or $helperEnd -le $helperStart) { throw 'Cannot locate production offline-state helper.' }
$helper = $source.Substring($helperStart, $helperEnd - $helperStart)
$setterStart = $source.IndexOf('        public bool IsActive')
$setterEnd = $source.IndexOf('        private void SetOfflineIfReady(', $setterStart)
$setter = $source.Substring($setterStart, $setterEnd - $setterStart)
$authStart = $source.IndexOf('        public void Handle(UpdateAuthorizationState update)')
$authEnd = $source.IndexOf('        public void Handle(UpdateConnectionState update)', $authStart)
$authHandler = $source.Substring($authStart, $authEnd - $authStart)

if ($setter -notmatch 'SetOfflineIfReady\(ProtoService\.GetAuthorizationState\(\)\)') { throw 'Deactivating a ready session no longer checks its authorization state.' }
if ($setter -match 'CacheService\.Options\.Online\s*=\s*value') { throw 'Inactive session still sends SetOption with the TDLib initialization flag.' }
if ($authHandler -notmatch 'SetOfflineIfReady\(update\.AuthorizationState\)') { throw 'The Ready transition is not connected to the offline-state helper.' }

$wrapper = @"
using Telegram.Td.Api;
public class SessionOfflineMock {
    public bool _isActive;
    public SessionOptionsMock CacheService = new SessionOptionsMock();
    public SessionProtoMock ProtoService = new SessionProtoMock();
    public bool Active { get { return _isActive; } set { _isActive = value; if (!value) SetOfflineIfReady(ProtoService.State); } }
    $helper
    public void AuthorizationChanged(AuthorizationState state) { SetOfflineIfReady(state); }
}
public class SessionOptionsMock { public SessionOptionsInnerMock Options = new SessionOptionsInnerMock(); }
public class SessionOptionsInnerMock { public bool OnlineValue = true; public int Writes; public bool Online { get { return OnlineValue; } set { OnlineValue = value; Writes++; } } }
public class SessionProtoMock { public AuthorizationState State; public AuthorizationState GetAuthorizationState() { return State; } }
namespace Telegram.Td.Api { public class AuthorizationState {} public class AuthorizationStateReady : AuthorizationState {} public class AuthorizationStateWaitTdlibParameters : AuthorizationState {} public class AuthorizationStateWaitPhoneNumber : AuthorizationState {} }
"@
Add-Type -TypeDefinition $wrapper

$session = [SessionOfflineMock]::new()
$session.Active = $false
if ($session.CacheService.Options.Writes -ne 0) { throw 'An inactive session sent online before authorization was ready.' }
$session.AuthorizationChanged([Telegram.Td.Api.AuthorizationStateWaitTdlibParameters]::new())
$session.AuthorizationChanged([Telegram.Td.Api.AuthorizationStateWaitPhoneNumber]::new())
if ($session.CacheService.Options.Writes -ne 0) { throw 'An unauthenticated state sent an online option.' }
$session.AuthorizationChanged([Telegram.Td.Api.AuthorizationStateReady]::new())
if ($session.CacheService.Options.Writes -ne 1 -or $session.CacheService.Options.OnlineValue) { throw 'A non-active session was not marked offline after reaching Ready.' }

$active = [SessionOfflineMock]::new()
$active.Active = $true
$active.AuthorizationChanged([Telegram.Td.Api.AuthorizationStateReady]::new())
if ($active.CacheService.Options.Writes -ne 0) { throw 'An active session was incorrectly marked offline.' }

Write-Output 'PASS: inactive sessions defer SetOption(online=false) until AuthorizationStateReady; active sessions remain untouched.'
