$ErrorActionPreference = 'Stop'

$appPath = Join-Path $PSScriptRoot '../../Amugram/App.xaml.cs'
$windowContextPath = Join-Path $PSScriptRoot '../../Amugram/Common/WindowContext.cs'
$app = [IO.File]::ReadAllText((Resolve-Path $appPath))
$windowContext = [IO.File]::ReadAllText((Resolve-Path $windowContextPath))

$frameStart = $app.IndexOf('Startup.frameGate.wait.begin', [StringComparison]::Ordinal)
$frameEnd = $app.IndexOf('Startup.firstFrame.completed', $frameStart, [StringComparison]::Ordinal)
if ($frameStart -lt 0 -or $frameEnd -lt $frameStart) {
    throw 'Startup first-frame diagnostic interval was not found.'
}
$frame = $app.Substring($frameStart, $frameEnd - $frameStart)
if ($frame -notmatch 'var frameGateTimer = System\.Diagnostics\.Stopwatch\.StartNew\(\);[\s\S]*?await StartupFrameGate\.ShowAsync\([\s\S]*?Startup\.frameGate\.elapsedMs=.*frameGateTimer\.ElapsedMilliseconds[\s\S]*?await window\.Dispatcher\.RunIdleAsync\(_ => \{ \}\);[\s\S]*?Startup\.dispatcherIdle\.elapsedMs=.*dispatcherIdleTimer\.ElapsedMilliseconds' -or
    $frame -notmatch 'var dispatcherIdleTimer = System\.Diagnostics\.Stopwatch\.StartNew\(\);') {
    throw 'First-frame and dispatcher-idle gates must report elapsed time without changing their await sequence.'
}

$authStart = $windowContext.IndexOf('var traceAuthReadyDispatch =', [StringComparison]::Ordinal)
$authEndMarker = '}, update.AuthorizationState is AuthorizationStateReady'
$authEndStart = $windowContext.IndexOf($authEndMarker, $authStart, [StringComparison]::Ordinal)
$authEnd = if ($authEndStart -ge 0) { $windowContext.IndexOf('CoreDispatcherPriority.Normal);', $authEndStart, [StringComparison]::Ordinal) } else { -1 }
if ($authStart -lt 0 -or $authEnd -lt $authStart) {
    throw 'Auth-ready dispatcher diagnostic interval was not found.'
}
$auth = $windowContext.Substring($authStart, $authEnd + 'CoreDispatcherPriority.Normal);'.Length - $authStart)
if ($auth -notmatch 'var authReadyQueuedAt = traceAuthReadyDispatch \? System\.Diagnostics\.Stopwatch\.GetTimestamp\(\) : 0;[\s\S]*?Navigation\.authReady\.dispatch\.queued[\s\S]*?Dispatcher\.Dispatch\(\(\) =>[\s\S]*?dispatch\.started\.queueMs=[\s\S]*?dispatch\.callback\.begin[\s\S]*?try[\s\S]*?if \(!IsCurrentAuthStateGeneration\(session\.Id, generation\)\)[\s\S]*?return;[\s\S]*?finally[\s\S]*?dispatch\.callback\.end' -or
    ([regex]::Matches($auth, 'Navigation\.authReady\.dispatch\.callback\.end')).Count -ne 1 -or
    $auth -notmatch '\}, update\.AuthorizationState is AuthorizationStateReady\s*\? CoreDispatcherPriority\.High\s*:\s*CoreDispatcherPriority\.Normal\);') {
    throw 'Auth-ready queue/callback timing must bracket the existing callback, cover early returns once, and preserve dispatcher priority.'
}

Write-Output 'Startup dispatcher diagnostic source contract passed.'
