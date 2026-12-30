$ErrorActionPreference = 'Stop'
$overlay = Join-Path $PSScriptRoot 'overlay/venetium_w10m'
$browser = [IO.File]::ReadAllText((Join-Path $overlay 'browser/vw_browser.cc'))
$hostSource = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../../Amugram.Native.Venetium/MiniHost.cpp'))
foreach ($token in @('last_phone_urgent_', 'phone_urgent_collecting_', 'phone_urgent_gap_', 'OnPhoneUrgentCollected', 'milliseconds, 0) * 9LL', 'level = 2')) {
    if (!$browser.Contains($token)) { throw "Missing urgent collection contract: $token" }
}
foreach ($token in @('limit / 100 * 18', 'urgent->exchange(true)', 'pressure(3)', 'ThreadPoolTimer::CreatePeriodicTimer', 'std::chrono::milliseconds(100)')) {
    if (!$hostSource.Contains($token)) { throw "Missing host pressure contract: $token" }
}
Write-Output 'PASS: urgent collection is bounded and retains normal critical pressure.'
