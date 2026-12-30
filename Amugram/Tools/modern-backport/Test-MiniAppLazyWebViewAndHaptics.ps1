$ErrorActionPreference = 'Stop'
$page = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Views/MiniAppPage.cs') -Raw
$constructorStart = $page.IndexOf('public MiniAppPage()')
$factoryStart = $page.IndexOf('private void EnsureLegacyWebView()')
$releaseStart = $page.IndexOf('private void ReleaseLegacyWebView()')
if ($constructorStart -lt 0 -or $factoryStart -le $constructorStart -or $releaseStart -le $factoryStart) {
    throw 'Missing legacy WebView lifecycle.'
}
if ($page.Substring($constructorStart, $factoryStart - $constructorStart).Contains('new WebView(')) {
    throw 'The Mini App constructor must not initialize EdgeHTML.'
}
foreach ($token in @('var web = new WebView();', 'web.NavigationStarting += NavigationStarting;',
    'web.NavigationStarting -= NavigationStarting;', '_layout.Children.Remove(web);',
    'EnsureLegacyWebView();', 'ReleaseLegacyWebView();', 'if (_web == null) return;',
    'MiniAppHapticCooldownMs = 250', 'System.Diagnostics.Stopwatch.GetTimestamp()',
    'System.Diagnostics.Stopwatch.Frequency', '_lastHapticTimestamp = now;', '_lastHapticTimestamp = 0;')) {
    if (!$page.Contains($token)) { throw "Missing Mini App lifecycle contract: $token" }
}
Write-Output 'PASS: legacy WebView is lazy and released; haptic repeats are dropped on a monotonic cooldown.'
