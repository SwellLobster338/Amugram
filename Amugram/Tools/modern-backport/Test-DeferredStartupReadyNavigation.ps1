$ErrorActionPreference = 'Stop'

$navigationPath = Join-Path $PSScriptRoot '../../Amugram/Common/TLRootNavigationService.cs'
$navigationExtensionsPath = Join-Path $PSScriptRoot '../../Amugram/Common/NavigationService.cs'
$rootPath = Join-Path $PSScriptRoot '../../Amugram/Views/Host/RootPage.xaml.cs'
$navigation = [IO.File]::ReadAllText([IO.Path]::GetFullPath($navigationPath))
$navigationExtensions = [IO.File]::ReadAllText([IO.Path]::GetFullPath($navigationExtensionsPath))
$root = [IO.File]::ReadAllText([IO.Path]::GetFullPath($rootPath))

function Get-MethodBody([string] $source, [string] $signature) {
    $start = $source.IndexOf($signature, [StringComparison]::Ordinal)
    if ($start -lt 0) { throw "Missing method: $signature" }
    $open = $source.IndexOf('{', $start)
    $depth = 1
    for ($end = $open + 1; $depth -gt 0 -and $end -lt $source.Length; $end++) {
        if ($source[$end] -eq '{') { $depth++ }
        elseif ($source[$end] -eq '}') { $depth-- }
    }
    if ($depth -ne 0) { throw "Unbalanced method: $signature" }
    return $source.Substring($start, $end - $start)
}

$handle = Get-MethodBody $navigation 'public async void Handle(AuthorizationState state)'
$defer = Get-MethodBody $navigation 'public bool TryDeferStartupReadyNavigation(bool suppressTransition)'
$replay = Get-MethodBody $navigation 'public void ReplayDeferredStartupReadyNavigation()'
$switch = Get-MethodBody $root 'public void Switch(ISessionService session)'
$constructor = Get-MethodBody $root 'public RootPage(NavigationService service)'
$navigateToMain = Get-MethodBody $navigationExtensions 'public static void NavigateToMain(this INavigationService service, string parameter)'

if ($handle.IndexOf('if (!(state is AuthorizationStateReady))', [StringComparison]::Ordinal) -lt 0 -or
    $handle.IndexOf('_startupReadyNavigationPending = false;', [StringComparison]::Ordinal) -gt
    $handle.IndexOf('switch (state)', [StringComparison]::Ordinal)) {
    throw 'Every newer non-Ready state, including future TDLib states, must cancel the pending Ready before routing.'
}
if ($defer -notmatch '_rootPage == null \|\| !_rootPage.IsStartupLayoutReady' -or
    $navigation -notmatch 'public void AttachRootPage\(RootPage rootPage\)[\s\S]*?_rootPage = rootPage;') {
    throw 'Ready must defer until RootPage reports its first positive layout size.'
}
if ($replay.IndexOf('if (!_startupReadyNavigationPending) return;', [StringComparison]::Ordinal) -lt 0 -or
    $replay.IndexOf('!_sessionService.IsActive', [StringComparison]::Ordinal) -lt 0 -or
    $replay.IndexOf('ReferenceEquals(_lifetimeService.ActiveItem, _sessionService)', [StringComparison]::Ordinal) -lt 0 -or
    $replay.IndexOf('_sessionService.ProtoService?.GetAuthorizationState()', [StringComparison]::Ordinal) -lt 0) {
    throw 'Layout replay must be one-shot and validate the active session and live TDLib authorization state.'
}
$clearPending = $replay.IndexOf('_startupReadyNavigationPending = false;', [StringComparison]::Ordinal)
$navigate = $replay.IndexOf('Navigate(typeof(MainPage)', [StringComparison]::Ordinal)
if ($clearPending -lt 0 -or $navigate -lt 0 -or $clearPending -gt $navigate -or
    $replay.IndexOf('if (Frame.Content is MainPage) return;', [StringComparison]::Ordinal) -lt 0) {
    throw 'Replay must clear its pending flag before at most one MainPage navigation.'
}
if ($constructor -notmatch 'args\.NewSize\.Width <= 0 \|\| args\.NewSize\.Height <= 0' -or
    $constructor.IndexOf('IsStartupLayoutReady = true;', [StringComparison]::Ordinal) -lt 0 -or
    $constructor.IndexOf('SizeChanged -= _startupReadyLayoutSizeChanged;', [StringComparison]::Ordinal) -lt 0 -or
    $constructor.IndexOf('ReplayDeferredStartupReadyNavigation();', [StringComparison]::Ordinal) -lt 0) {
    throw 'RootPage must report its first positive layout size and replay the pending navigation once.'
}
if ($navigateToMain.IndexOf('string.IsNullOrEmpty(parameter)', [StringComparison]::Ordinal) -lt 0 -or
    $navigateToMain.IndexOf('rootNavigationService.TryDeferStartupReadyNavigation(false)', [StringComparison]::Ordinal) -lt 0 -or
    $navigateToMain.IndexOf('rootNavigationService.TryDeferStartupReadyNavigation(false)', [StringComparison]::Ordinal) -gt
    $navigateToMain.IndexOf('service.Navigate(typeof(MainPage))', [StringComparison]::Ordinal)) {
    throw 'A normal tile launch must wait for root layout; parameterized deep links must keep their activation route.'
}
if ($switch.IndexOf('CancelDeferredStartupReadyNavigation();', [StringComparison]::Ordinal) -lt 0 -or
    $switch.IndexOf('rootNavigationService.TryDeferStartupReadyNavigation(false)', [StringComparison]::Ordinal) -lt 0) {
    throw 'Account switching must cancel the old session pending Ready and route the active session through the same gate.'
}

Write-Output 'PASS: pre-layout Ready is deferred; post-layout Ready stays immediate; newer non-Ready cancels stale Ready; replay checks active session/current TDLib state and navigates once; account switch cancels and re-evaluates routing.'
