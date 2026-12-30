$ErrorActionPreference = 'Stop'
$code = Get-Content -Raw (Join-Path $PSScriptRoot '../../Amugram/Views/MiniAppPage.cs')
foreach ($required in @(
    'retry.Click += (sender, args) => RetryCurrentMiniApp()',
    'private void RetryCurrentMiniApp()', 'uri.Scheme != "https"',
    '++_navigationGeneration', '_nativeReceivedEvent = false',
    '_nativeView.Navigate(uri.AbsoluteUri', 'RetryNavigation();',
    'AutomationProperties.SetName(retry, Strings.Resources.Retry)'
)) {
    if (!$code.Contains($required)) { throw "Missing manual retry contract: $required" }
}
Write-Output 'PASS: explicit retry, HTTPS, native navigation and accessibility contracts.'
