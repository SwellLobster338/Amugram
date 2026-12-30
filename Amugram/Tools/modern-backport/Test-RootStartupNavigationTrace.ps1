$ErrorActionPreference = 'Stop'

$path = Join-Path $PSScriptRoot '../../Amugram/Views/Host/RootPage.xaml.cs'
$source = [IO.File]::ReadAllText((Resolve-Path $path))

$navigatedStart = $source.IndexOf('private void OnNavigated(object sender, NavigationEventArgs e)', [StringComparison]::Ordinal)
$navigatedEnd = $source.IndexOf('private void InitializeLocalization()', $navigatedStart, [StringComparison]::Ordinal)
if ($navigatedStart -lt 0 -or $navigatedEnd -lt $navigatedStart) {
    throw 'Root navigation lifecycle was not found.'
}
$navigated = $source.Substring($navigatedStart, $navigatedEnd - $navigatedStart)
if ($navigated -notmatch '!_startupNavigationTraceStarted[\s\S]*?StartupContentTraceTimer = System\.Diagnostics\.Stopwatch\.StartNew\(\)[\s\S]*?Root\.startupNavigation\.begin' -or
    $navigated -notmatch 'BeginStartupLayoutTrace\(e\.Content as FrameworkElement, sender as Frame\)[\s\S]*?WaitForStartupContent\(e\.Content as FrameworkElement\)[\s\S]*?if \(e\.Content is IRootContentPage content\)[\s\S]*?InitializeNavigation\(sender as Frame\)[\s\S]*?Root\.startupNavigation\.setup\.elapsedMs=') {
    throw 'Root startup navigation timing must bracket the existing content readiness and navigation setup without moving calls.'
}

$waitStart = $source.IndexOf('private void WaitForStartupContent(FrameworkElement page)', [StringComparison]::Ordinal)
$waitEnd = $source.IndexOf('public void UpdateComponent()', $waitStart, [StringComparison]::Ordinal)
if ($waitStart -lt 0 -or $waitEnd -lt $waitStart) {
    throw 'Root content readiness lifecycle was not found.'
}
$wait = $source.Substring($waitStart, $waitEnd - $waitStart)
if ($wait -notmatch 'Root\.startupContent\.wait page=[\s\S]*?if \(IsStartupContentReady\(page\)\)[\s\S]*?HideStartupOverlay\(\)[\s\S]*?page\.Loaded \+= loaded' -or
    $wait -notmatch 'page\.Loaded -= loaded[\s\S]*?Root\.startupContent\.loaded elapsedMs=[\s\S]*?if \(IsStartupContentReady\(page\)\) HideStartupOverlay\(\)') {
    throw 'Root startup content diagnostics must preserve the immediate-ready and Loaded callback behavior.'
}

$hideStart = $source.IndexOf('private void HideStartupOverlay()', [StringComparison]::Ordinal)
$hideEnd = $source.IndexOf('private static bool IsAuthorizationResolved', $hideStart, [StringComparison]::Ordinal)
$hide = $source.Substring($hideStart, $hideEnd - $hideStart)
if ($hide -notmatch 'mainPage\.OnAuthorizationReady\(\)[\s\S]*?InitializeNavigation\(_navigationService\.Frame\)[\s\S]*?Root\.firstContent\.ready[\s\S]*?Root\.startupContent\.ready\.elapsedMs=') {
    throw 'Startup ready timing must remain after MainPage authorization initialization and the first-content marker.'
}

if ($source -notmatch 'Root\.startupNavigation\.dimensions root=[\s\S]*?:navigation=[\s\S]*?:frame=[\s\S]*?:page=[\s\S]*?:windowContentType=[\s\S]*?:windowContent=[\s\S]*?:windowBounds=' -or
    $source -notmatch 'var window = Window\.Current;[\s\S]*?var windowContent = window\?\.Content;[\s\S]*?var windowContentElement = windowContent as FrameworkElement;[\s\S]*?var windowBounds = window\?\.Bounds \?\? Rect\.Empty;' -or
    $source -notmatch 'page\.SizeChanged \+= _startupLayoutTraceSizeChanged[\s\S]*?page\.Unloaded \+= _startupLayoutTraceUnloaded' -or
    $source -notmatch 'args\.NewSize\.Width <= 0 \|\| args\.NewSize\.Height <= 0[\s\S]*?Root\.startupLayout\.firstNonZeroSizeChanged elapsedMs=[\s\S]*?StopStartupLayoutTrace\(\)' -or
    $source -notmatch '_startupLayoutTracePage\.SizeChanged -= _startupLayoutTraceSizeChanged[\s\S]*?_startupLayoutTracePage\.Unloaded -= _startupLayoutTraceUnloaded') {
    throw 'The first non-zero layout event must be timed once, and both event subscriptions must be removed after sizing or unload.'
}

Write-Output 'Root startup navigation/readiness diagnostic source contract passed.'
