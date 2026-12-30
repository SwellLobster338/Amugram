$ErrorActionPreference = 'Stop'
$sourcePath = Join-Path $PSScriptRoot '../../Amugram/ViewModels/SignIn/SignInViewModel.cs'
$source = [IO.File]::ReadAllText((Resolve-Path $sourcePath))

function Extract-Method([string]$text, [string]$signature) {
    $start = $text.IndexOf($signature, [StringComparison]::Ordinal)
    if ($start -lt 0) { throw "Missing production method: $signature" }
    $open = $text.IndexOf('{', $start)
    $depth = 0
    for ($i = $open; $i -lt $text.Length; $i++) {
        if ($text[$i] -eq '{') { $depth++ }
        elseif ($text[$i] -eq '}') {
            $depth--
            if ($depth -eq 0) { return $text.Substring($start, $i - $start + 1) }
        }
    }
    throw "Unclosed production method: $signature"
}

$guard = Extract-Method $source 'private static bool IsPhoneNumberAuthenticationState(AuthorizationState state)'
$canSend = Extract-Method $source 'private bool CanSendPhoneNumber()'
$navigation = Extract-Method $source 'public override Task OnNavigatedToAsync(object parameter, NavigationMode mode, IDictionary<string, object> state)'
$switchQr = Extract-Method $source 'private async void SwitchExecute()'
if (-not $source.Contains('if (authState == null || authState is AuthorizationStateWaitTdlibParameters)')) {
    throw 'Sign-in must handle the pre-authorization state explicitly.'
}
if (-not $navigation.Contains('authState == null || authState is AuthorizationStateWaitTdlibParameters') -or
    -not $navigation.Contains('IsLoading = false;') -or
    -not $navigation.Contains('WatchTdlibInitializationFailure(_signInViewGeneration)')) {
    throw 'The local sign-in form must not show a permanent connection spinner before TDLib authorization is ready.'
}
if ($switchQr.Contains('signin.qr.request.deferred:state=') -and $switchQr.Contains('IsLoading = true;')) {
    throw 'A deferred QR request must not turn on the phone loading indicator.'
}
if (-not $source.Contains('TDLibStartupError_') -or -not $source.Contains('signin.parameters.error.visible') -or
    -not $source.Contains('signin.parameters.timeout.visible') -or
    -not $source.Contains('Close this sign-in page and open Add Account again to retry.')) {
    throw 'SetTdlibParameters errors must be shown instead of being represented as a pending spinner.'
}
if (-not $source.Contains('if (!IsPhoneNumberAuthenticationState(authorizationState))') -or
    -not $source.Contains('SendCommand?.RaiseCanExecuteChanged();')) {
    throw 'Early QR requests must be blocked and phone availability refreshed when authorization is re-evaluated.'
}
$harness = @"
public class AuthorizationState { }
public class AuthorizationStateWaitTdlibParameters : AuthorizationState { }
public class AuthorizationStateWaitPhoneNumber : AuthorizationState { }
public class AuthorizationStateWaitOtherDeviceConfirmation : AuthorizationState { }
public class AuthorizationStateWaitPremiumPurchase : AuthorizationState { }
public class AuthorizationStateWaitEmailAddress : AuthorizationState { }
public class AuthorizationStateWaitEmailCode : AuthorizationState { }
public class AuthorizationStateWaitCode : AuthorizationState { }
public class AuthorizationStateWaitRegistration : AuthorizationState { }
public class AuthorizationStateWaitPassword : AuthorizationState { }
public class AuthorizationStateReady : AuthorizationState { }
public class AuthorizationGuardProbe {
    public bool IsLoading;
    public bool _sendingPhoneNumber;
    public AuthorizationState State;
    public bool CanSendPhoneNumber() { return !IsLoading && !_sendingPhoneNumber && IsPhoneNumberAuthenticationState(State); }
    $guard
}
"@
Add-Type -TypeDefinition $harness
$probe = [AuthorizationGuardProbe]::new()
$probe.State = $null
if ($probe.CanSendPhoneNumber()) { throw 'Phone request must be blocked before first authorization update.' }
$probe.State = [AuthorizationStateWaitTdlibParameters]::new()
if ($probe.CanSendPhoneNumber()) { throw 'Phone request must be blocked until SetTdlibParameters completes.' }
$valid = @(
    [AuthorizationStateWaitPhoneNumber]::new(),
    [AuthorizationStateWaitOtherDeviceConfirmation]::new(),
    [AuthorizationStateWaitPremiumPurchase]::new(),
    [AuthorizationStateWaitEmailAddress]::new(),
    [AuthorizationStateWaitEmailCode]::new(),
    [AuthorizationStateWaitCode]::new(),
    [AuthorizationStateWaitRegistration]::new(),
    [AuthorizationStateWaitPassword]::new()
)
foreach ($state in $valid) {
    $probe.State = $state
    if (-not $probe.CanSendPhoneNumber()) { throw "Phone request must remain available from $($state.GetType().Name)." }
}
$probe.State = [AuthorizationStateReady]::new()
if ($probe.CanSendPhoneNumber()) { throw 'Phone request must not be sent from a logged-in state.' }
Write-Output 'PASS: phone submission is blocked for null/pre-parameter/ready states and allowed only in TDLib authorization input states.'

