$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent (Split-Path -Parent (Split-Path -Parent $PSScriptRoot))
$pagePath = Join-Path $root 'Amugram\Amugram\Views\MiniAppPage.cs'
$page = Get-Content -LiteralPath $pagePath -Raw

$checks = @(
    @{ Name = 'routes Telegram orientation lock event'; Pattern = 'type == "web_app_toggle_orientation_lock"' },
    @{ Name = 'reads the optional locked boolean'; Pattern = 'orientationData\.GetNamedBoolean\("locked"\)' },
    @{ Name = 'ignores malformed orientation payloads'; Pattern = 'orientationData\["locked"\]\.ValueType != JsonValueType\.Boolean' },
    @{ Name = 'applies lock state through the helper'; Pattern = '_orientationLock\.SetLocked\(locked\)' },
    @{ Name = 'unlocks when Mini App navigation changes'; Pattern = 'StopMiniAppGyroscope\(false\);[\s\S]{0,100}_orientationLock\.SetLocked\(false\);[\s\S]{0,100}var generation = \+\+_navigationGeneration' }
)

foreach ($check in $checks) {
    if ($page -notmatch $check.Pattern) {
        throw "FAIL: $($check.Name)"
    }
    Write-Output "PASS: $($check.Name)"
}

# Scope the exit check to the navigation handler and the cleanup it calls.
$start = $page.IndexOf('protected override void OnNavigatedFrom(NavigationEventArgs e)')
if ($start -lt 0) { throw 'Missing navigation handler.' }
$close = $page.IndexOf('private void CloseMiniAppPage()', $start)
if ($close -le $start) { throw 'Missing navigation cleanup.' }
$end = $page.IndexOf('private void ', $close + 1)
if ($end -le $close) { throw 'Missing cleanup boundary.' }
$navigation = $page.Substring($start, $close - $start)
$cleanup = $page.Substring($close, $end - $close)
if (!$navigation.Contains('CloseMiniAppPage();') -or !$cleanup.Contains('_orientationLock.SetLocked(false);')) {
    throw 'FAIL: unlock orientation when leaving the Mini App'
}
Write-Output 'PASS: unlocks when leaving the Mini App'
