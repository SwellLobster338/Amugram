$ErrorActionPreference = 'Stop'
$root = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$text = [IO.File]::ReadAllText((Join-Path $root 'Amugram\Views\MiniAppPage.cs'))
$start = $text.IndexOf('private void NavigationStarting(')
if ($start -lt 0) { throw 'Navigation handler missing' }
$end = $text.IndexOf('CancelMiniAppPendingActions();', $start)
if ($end -le $start) { throw 'Navigation guard missing' }
$guard = $text.Substring($start, $end - $start)
foreach ($required in @(
    '!IsSameHttpsOrigin(e.Uri, _origin)',
    'e.Cancel = true;',
    '"missing_uri"', '"missing_origin"', '"scheme"', '"authority"',
    '_web.Visibility = Visibility.Collapsed;',
    '_errorPanel.Visibility = Visibility.Visible;'
)) {
    if (!$guard.Contains($required)) { throw "Missing navigation guard: $required" }
}
if ($guard -match 'e\.Uri\.(AbsoluteUri|ToString|Host|Authority)') { throw 'Navigation diagnostics must not contain URLs' }
Write-Output 'Mini App navigation cancellation contract passed'
