$ErrorActionPreference = 'Stop'

$path = Join-Path $PSScriptRoot '../../Amugram/Views/Host/RootPage.xaml.cs'
$source = [IO.File]::ReadAllText((Resolve-Path $path))
$switchStart = $source.IndexOf('public void Switch(ISessionService session)', [StringComparison]::Ordinal)
$switchEnd = $source.IndexOf('private static bool IsUnresolvedSessionFrame', $switchStart, [StringComparison]::Ordinal)
if ($switchStart -lt 0 -or $switchEnd -lt $switchStart) {
    throw 'Root account-switch lifecycle was not found.'
}
$switch = $source.Substring($switchStart, $switchEnd - $switchStart)

if ($switch -notmatch 'var reusingExistingRootContent = service\?\.Frame\?\.Content is IRootContentPage;') {
    throw 'RootPage must identify an already-loaded account page before switching to its cached frame.'
}
if ($switch -notmatch 'Navigation\.Content = service\.Frame;[\s\S]*?if \(reusingExistingRootContent\)[\s\S]*?InitializeNavigation\(service\.Frame\);[\s\S]*?switchedMainPage\.OnAuthorizationReady\(\);') {
    throw 'Reusing an account frame must restore root identity binding and authorized MainPage work after assigning the frame.'
}
if ($switch -notmatch 'Root\.switch\.rebindReusedRoot:session=') {
    throw 'Account-frame rebind must be traceable in startup diagnostics.'
}
if ($switch -match 'Destroy\(_navigationService\)' -or
    $switch -notmatch 'DetachNavigationService\(_navigationService\)' -or
    $switch -notmatch '_lifetime\.ActiveItem = session;[\s\S]*?DetachNavigationService\(_navigationService\);') {
    throw 'Switching to another account must detach the outgoing root while preserving that session navigation service.'
}
if ($switch -match 'Navigate\(typeof\(BlankPage\)\)|ClearCache\(') {
    throw 'Account switching must not clear the outgoing frame or its navigation history.'
}

$rootPath = Join-Path $PSScriptRoot '../../Amugram/Views/Host/RootPage.xaml.cs'
$rootSource = [IO.File]::ReadAllText((Resolve-Path $rootPath))
$detachStart = $rootSource.IndexOf('private void DetachNavigationService(', [StringComparison]::Ordinal)
$detachEnd = $rootSource.IndexOf('private void OnNavigating(', $detachStart, [StringComparison]::Ordinal)
if ($detachStart -lt 0 -or $detachEnd -lt $detachStart) {
    throw 'The outgoing account navigation detach helper was not found.'
}
$detach = $rootSource.Substring($detachStart, $detachEnd - $detachStart)
if ($detach -notmatch 'content\.Root = null;[\s\S]*?master\.Frame\.Navigating -= OnNavigating;[\s\S]*?master\.Frame\.Navigated -= OnNavigated;' -or
    $detach -match 'Dispose\(|ClearCache\(|NavigationServices\.Remove|Navigate\(typeof\(BlankPage\)\)') {
    throw 'Detaching the outgoing account must release RootPage bindings and handlers without disposing/clearing its cached frame.'
}
if ($rootSource -notmatch 'InitializeUser\(MainViewModel viewModel\)[\s\S]*?viewModel\.CacheService\.GetUser\(viewModel\.CacheService\.Options\.MyId\)[\s\S]*?SendAsync\(new GetMe\(\)\)[\s\S]*?ReferenceEquals\(_lifetime\?\.ActiveItem, session\)[\s\S]*?UpdateAccountIdentity\(viewModel, user\);') {
    throw 'Account identity must use the selected session cache and reject stale GetMe responses.'
}

Write-Output 'Root account-switch refresh and cached-frame preservation contracts passed.'
