# Source contracts for the Telegram game host. Device playback is a separate check.
$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../../Amugram/Views'
$code = Get-Content -Raw (Join-Path $root 'GamePage.xaml.cs')
$xaml = Get-Content -Raw (Join-Path $root 'GamePage.xaml')
foreach ($required in @(
    'new Amugram.Venetium.MiniAppView()', '_nativeView.Navigate(uri.AbsoluteUri',
    '_nativeView.WebEvent += NativeWebEvent', '_nativeView.StartupFailed += NativeStartupFailed',
    'uri.Scheme != "https"', 'uri.UserInfo', 'caller.Scheme != "https"',
    'caller.Authority, _gameUri.Authority', 'type != "share_score" && type != "share_game"',
    'ShowAsync(message, type == "share_score")', 'view.WebEvent -= NativeWebEvent',
    'view.StartupFailed -= NativeStartupFailed', 'view.Close()'
)) {
    if (!$code.Contains($required)) { throw "Missing game host contract: $required" }
}
if ($xaml -match '<WebView\b' -or $xaml -notmatch 'x:Name="GameContent"') {
    throw 'The game page must host the native renderer by default.'
}
Write-Output 'PASS: game host, origin, share and lifecycle contracts.'