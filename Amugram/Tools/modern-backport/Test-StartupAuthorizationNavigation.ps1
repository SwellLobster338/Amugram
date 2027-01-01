$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '../../Amugram')).Path
$navigation = Get-Content (Join-Path $root 'Common/TLRootNavigationService.cs') -Raw
$hostPage = Get-Content (Join-Path $root 'Views/Host/RootPage.xaml.cs') -Raw

# A transient parameter handshake must not create a phone-entry page or
# invalidate a pending Ready navigation when its UI callback arrives late.
$waitGuard = $navigation.IndexOf('if (state is AuthorizationStateWaitTdlibParameters) return;')
$invalidate = $navigation.IndexOf('if (!(state is AuthorizationStateReady))')
if ($waitGuard -lt 0 -or $invalidate -lt $waitGuard -or
    $navigation -match 'case AuthorizationStateWaitTdlibParameters') {
    throw 'The transient TDLib handshake can trigger navigation.'
}
if ($navigation -notmatch 'state.GetType\(\) != current.GetType\(\)' -or
    $hostPage -match 'AuthorizationStateWaitTdlibParameters') {
    throw 'Stale authorization or startup overlay handling is not guarded.'
}
foreach ($state in 'Ready', 'WaitPhoneNumber', 'WaitCode', 'WaitPassword', 'WaitRegistration') {
    if ($navigation -notmatch ('case AuthorizationState' + $state + '\b')) {
        throw "Actionable state $state is missing."
    }
}
Write-Output 'PASS: transient authorization stays on the loading shell; actionable states still navigate.'
