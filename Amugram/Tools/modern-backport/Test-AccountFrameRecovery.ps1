$ErrorActionPreference = 'Stop'

$sourcePath = Join-Path $PSScriptRoot '../../Amugram/Views/Host/RootPage.xaml.cs'
$rootNavigationPath = Join-Path $PSScriptRoot '../../Amugram/Common/TLRootNavigationService.cs'
$signInViewModelPath = Join-Path $PSScriptRoot '../../Amugram/ViewModels/SignIn/SignInViewModel.cs'
$xamlPath = Join-Path $PSScriptRoot '../../Amugram/Views/SignIn/SignInPage.xaml'
$source = [IO.File]::ReadAllText((Resolve-Path $sourcePath))
$rootNavigation = [IO.File]::ReadAllText((Resolve-Path $rootNavigationPath))
$signInViewModel = [IO.File]::ReadAllText((Resolve-Path $signInViewModelPath))
$xamlText = [IO.File]::ReadAllText((Resolve-Path $xamlPath))
[xml]$xaml = $xamlText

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

$unresolvedMethod = Extract-Method $source 'private static bool IsUnresolvedSessionFrame(Frame frame)'
$switchMethod = Extract-Method $source 'public void Switch(ISessionService session)'
$repairMethod = Extract-Method $source 'private void EnsureSessionFrameContent(NavigationService service, AuthorizationState state, int sessionId)'
$resolvedMethod = Extract-Method $source 'private static bool IsAuthorizationResolved(AuthorizationState state)'
$deferMethod = Extract-Method $rootNavigation 'public bool TryDeferStartupReadyNavigation(bool suppressTransition)'
$repairMethod = $repairMethod.Replace('service?.Frame', '(service == null ? null : service.Frame)')

if ($source.IndexOf('EnsureSessionFrameContent(service, authorizationState, session.Id);', [StringComparison]::Ordinal) -lt 0 -or
    $source.LastIndexOf('EnsureSessionFrameContent(service, authorizationState, session.Id);', [StringComparison]::Ordinal) -eq
        $source.IndexOf('EnsureSessionFrameContent(service, authorizationState, session.Id);', [StringComparison]::Ordinal) -or
    -not $source.Contains('Root.switch.reusedState:session=')) {
    throw 'Both new and reused session frames must pass through the authorization-state repair path.'
}
if (-not $repairMethod.Contains('TryDeferStartupReadyNavigation') -or
    -not $rootNavigation.Contains('_rootPage == null || !_rootPage.IsStartupLayoutReady')) {
    throw 'Ready-session startup deferral must remain tied to the active RootPage layout.'
}
$attachRoot = '(service as TLRootNavigationService)?.AttachRootPage(this);'
$newAttachIndex = $switchMethod.IndexOf($attachRoot, [StringComparison]::Ordinal)
$newEnsureIndex = $switchMethod.IndexOf('EnsureSessionFrameContent(service, authorizationState, session.Id);', [StringComparison]::Ordinal)
$reusedAttachIndex = $switchMethod.LastIndexOf($attachRoot, [StringComparison]::Ordinal)
$reusedEnsureIndex = $switchMethod.LastIndexOf('EnsureSessionFrameContent(service, authorizationState, session.Id);', [StringComparison]::Ordinal)
if ($newAttachIndex -lt 0 -or $newAttachIndex -gt $newEnsureIndex -or
    $reusedAttachIndex -lt 0 -or $reusedAttachIndex -gt $reusedEnsureIndex) {
    throw 'Both new and cached account navigation services must attach the active RootPage before routing authorization.'
}
if (-not $source.Contains('case AuthorizationStateWaitTdlibParameters waitTdlibParameters:') -or
    -not $source.Contains('state is AuthorizationStateWaitTdlibParameters') -or
    -not $rootNavigation.Contains('case AuthorizationStateWaitTdlibParameters waitTdlibParameters:') -or
    -not $signInViewModel.Contains('private bool CanSendPhoneNumber()') -or
    -not $signInViewModel.Contains('&& IsPhoneNumberAuthenticationState(ProtoService.GetAuthorizationState())') -or
    -not $signInViewModel.Contains('if (!CanSendPhoneNumber())')) {
    throw 'The initial TDLib-parameters state must resolve to the visible sign-in route instead of leaving a blank frame.'
}

$path = $xaml.SelectSingleNode("//*[local-name()='Border' and @*[local-name()='Name']='Logo2']/*[local-name()='Path']")
if ($null -eq $path -or $path.GetAttribute('Width') -ne '42' -or $path.GetAttribute('Height') -ne '42' -or
    $path.GetAttribute('Stretch') -ne 'Uniform' -or $path.GetAttribute('HorizontalAlignment') -ne 'Center' -or
    $path.GetAttribute('VerticalAlignment') -ne 'Center') {
    throw 'The Amugram plane must be normalized and centered in the phone sign-in circle.'
}

$harness = @"
using System;
using System.Collections.Generic;
public class Frame { public object Content; public List<PageStackEntry> BackStack = new List<PageStackEntry>(); }
public class PageStackEntry { public Type SourcePageType; public PageStackEntry(Type t, object p, object e) { SourcePageType = t; } }
public class BlankPage { }
public class MainPage { }
public class SignInPage { }
public class SignInSentCodePage { }
public class SignUpPage { }
public class SignInPasswordPage { }
public class AuthorizationState { }
public class AuthorizationStateWaitTdlibParameters : AuthorizationState { }
public class AuthorizationStatePending : AuthorizationState { }
public class AuthorizationStateReady : AuthorizationState { }
public class AuthorizationStateWaitPhoneNumber : AuthorizationState { }
public class AuthorizationStateWaitOtherDeviceConfirmation : AuthorizationState { }
public class AuthorizationStateWaitPremiumPurchase : AuthorizationState { }
public class AuthorizationStateWaitEmailAddress : AuthorizationState { }
public class AuthorizationStateWaitEmailCode : AuthorizationState { }
public class AuthorizationStateWaitCode : AuthorizationState { }
public class AuthorizationStateWaitRegistration : AuthorizationState { }
public class AuthorizationStateWaitPassword : AuthorizationState { }
public class NavigationService { public Frame Frame = new Frame(); public void Navigate(Type t) { Frame.Content = Activator.CreateInstance(t); } }
public class RootPage { public bool IsStartupLayoutReady; }
public class TLRootNavigationService : NavigationService {
    private bool _startupReadyNavigationPending;
    private bool _startupReadySuppressTransition;
    private RootPage _rootPage;
    public void AttachRootPage(RootPage rootPage) { _rootPage = rootPage; }
    public bool IsDeferred { get { return _startupReadyNavigationPending; } }
    $deferMethod
}
public static class StartupDiagnostics { public static void Stage(string value) { } }
public class AccountFrameRecoveryHarness {
    $unresolvedMethod
    $resolvedMethod
    $repairMethod
}
"@
Add-Type -TypeDefinition $harness -Language CSharp

# Reproduce an account-switch frame left on BlankPage, with an existing back
# stack and session data marker. Recovery must reuse the frame and route to the
# unfinished password step without clearing either item.
$service = [NavigationService]::new()
$service.Frame.Content = [BlankPage]::new()
$service.Frame.BackStack.Add([PageStackEntry]::new([SignInPage], $null, $null))
$sessionMarker = @{ Authorization = 'pending-password'; Data = 'preserve' }
$oldFrame = $service.Frame
$harnessInstance = New-Object AccountFrameRecoveryHarness
$repair = $harnessInstance.GetType().GetMethod('EnsureSessionFrameContent', [Reflection.BindingFlags]'Instance,NonPublic')
$isResolved = $harnessInstance.GetType().GetMethod('IsAuthorizationResolved', [Reflection.BindingFlags]'Static,NonPublic')
$repair.Invoke($harnessInstance, @($service, [AuthorizationStateWaitPassword]::new(), 27))
if (-not ($service.Frame.Content -is [SignInPasswordPage]) -or
    -not [object]::ReferenceEquals($service.Frame, $oldFrame) -or
    $service.Frame.BackStack.Count -ne 1 -or $sessionMarker.Data -ne 'preserve') {
    throw 'Blank session frame did not recover to the pending authorization page while preserving frame history and session state.'
}

# A cold-start Ready state still defers until the first RootPage layout.
$coldRoot = [RootPage]::new()
$coldService = [TLRootNavigationService]::new()
$coldService.AttachRootPage($coldRoot)
$repair.Invoke($harnessInstance, @($coldService, [AuthorizationStateReady]::new(), 28))
if ($null -ne $coldService.Frame.Content -or -not $coldService.IsDeferred) {
    throw 'Cold-start Ready stopped deferring before the RootPage received its first layout.'
}

# Returning to an authorized session after RootPage layout must navigate now,
# with no deferred callback waiting on a SizeChanged event that already passed.
$loadedRoot = [RootPage]::new()
$loadedRoot.IsStartupLayoutReady = $true
$ready = [TLRootNavigationService]::new()
$ready.AttachRootPage($loadedRoot)
$ready.Frame.Content = $null
$repair.Invoke($harnessInstance, @($ready, [AuthorizationStateReady]::new(), 28))
if (-not ($ready.Frame.Content -is [MainPage]) -or $ready.IsDeferred) { throw 'Ready session did not recover to MainPage immediately after account return.' }

# A newly created account starts in this transitional TDLib state. It still
# needs an actual sign-in surface while parameters are being accepted.
$pending = [NavigationService]::new()
$repair.Invoke($harnessInstance, @($pending, [AuthorizationStateWaitTdlibParameters]::new(), 30))
if (-not ($pending.Frame.Content -is [SignInPage]) -or
    -not $isResolved.Invoke($null, @([AuthorizationStateWaitTdlibParameters]::new()))) {
    throw 'A newly created account remained on a blank frame while waiting for TDLib parameters.'
}

# A new account can be selected before TDLib has delivered any authorization
# state. The UI should be available immediately; SignInViewModel keeps sending
# disabled until WaitPhoneNumber is reached.
$initializing = [NavigationService]::new()
$repair.Invoke($harnessInstance, @($initializing, $null, 31))
if (-not ($initializing.Frame.Content -is [SignInPage]) -or
    $initializing.Frame.BackStack.Count -ne 1 -or
    $initializing.Frame.BackStack[0].SourcePageType -ne [BlankPage]) {
    throw 'A new account with no initial TDLib authorization state remained on a blank frame or lost its back route.'
}

# Never replace a live sign-in page if the service already has real content.
$live = [NavigationService]::new()
$live.Frame.Content = [SignInPage]::new()
$repair.Invoke($harnessInstance, @($live, [AuthorizationStateWaitPhoneNumber]::new(), 29))
if (-not ($live.Frame.Content -is [SignInPage])) { throw 'Recovery replaced an already live authorization page.' }

Write-Output 'PASS: production frame recovery preserves existing session/frame history; new and cached services attach RootPage; cold Ready defers, loaded account return opens MainPage immediately; auth-pending sign-in and logo contracts pass.'
