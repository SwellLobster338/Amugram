$ErrorActionPreference = 'Stop'
$root = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$hostSource = [IO.File]::ReadAllText((Join-Path $root 'Amugram.Native.Venetium/MiniHost.cpp'))
$viewSource = [IO.File]::ReadAllText((Join-Path $root 'Amugram.Native.Venetium/MiniAppView.cpp'))
$viewHeader = [IO.File]::ReadAllText((Join-Path $root 'Amugram.Native.Venetium/MiniAppView.h'))
$guardSource = [IO.File]::ReadAllText((Join-Path $root 'Amugram.Native.Venetium/MiniMemoryGuard.h'))
$appSource = [IO.File]::ReadAllText((Join-Path $root 'Amugram/App.xaml.cs'))
$closeStart = $hostSource.IndexOf('extern "C" void MiniClose(')
if ($closeStart -lt 0) { throw 'Missing Mini App close handler.' }
$closeSource = $hostSource.Substring($closeStart)
if ($closeSource.Contains('app_state(') -or $closeSource.Contains('memory_pressure(3)')) {
    throw 'Closing a tab must not suspend the application or request urgent collection.'
}
if (!$hostSource.Contains('MiniSetApplicationSuspended(bool suspended)') -or
    !$appSource.Contains('MiniAppView.SetApplicationSuspended(true)') -or
    !$appSource.Contains('MiniAppView.SetApplicationSuspended(false)')) {
    throw 'The engine must receive the real application lifecycle.'
}
foreach ($token in @(
    'RawPixelsPerViewPixel()',
    'limit > 0 && limit <= 512ULL * 1024 * 1024',
    'MiniAppNeedsUrgentCollection(usage, limit)',
    'pressure_sent_urgent',
    'scale = 1.0;',
    'params.scale = s->scale;',
    '--enable-features=MemoryCacheStrongReference:',
    'memory_cache_strong_ref_total_size_threshold/4194304/',
    'memory_cache_strong_ref_resource_size_threshold/1048576',
    'params.jit = true;',
    'EvaluateMiniAppGuard(usage, limit, projectedGrowth,',
    's->previousMemoryUsage = usage;',
    'now - s->lastPressureAt >= interval',
    'std::chrono::milliseconds(500)',
    'MiniIsMemoryPressureFailure(void* p)'
)) {
    if (!$hostSource.Contains($token)) { throw "Missing native policy contract: $token" }
}
if ($hostSource.Contains('scale = 0.65;') -or $hostSource.Contains('scale = 0.5;')) {
    throw 'Mini Apps must render at the display scale.'
}
if ($hostSource.Contains('MiniAppNeedsBurstCollection') -or $hostSource.Contains('pressure_sent_burst')) {
    throw 'Short allocation bursts must not force a full collection during loading.'
}
# Cold and warm starts must both own a real tab before authorizing an origin.
$create = 'SetRootTab(*s, host.api().tab_create("", 1));'
if (!$hostSource.Contains('--vw-no-initial-tab') -or !$hostSource.Contains('params.initialUrl.clear();') -or
    $hostSource.Contains('s->tab = 1;') -or [regex]::Matches($hostSource, [regex]::Escape($create)).Count -ne 2) {
    throw 'Mini Apps must request the tab ID on both cold and warm starts.'
}
foreach ($branch in ($hostSource -split [regex]::Escape($create) | Select-Object -Skip 1)) {
    $authorize = $branch.IndexOf('authorize(s->tab, s->origin.c_str());')
    $navigate = $branch.IndexOf('host.api().tab_navigate(s->tab, s->url.c_str());')
    if ($authorize -lt 0 -or $navigate -lt $authorize) { throw 'Authorize the owned tab before navigation.' }
}
$pressure = $hostSource.IndexOf('host.api().memory_pressure(level);')
$guard = $hostSource.IndexOf('EvaluateMiniAppGuard(usage, limit, projectedGrowth,')
if ($pressure -lt 0 -or $guard -le $pressure) { throw 'Critical trim must precede quota observation.' }
foreach ($token in @('kMiniAppGuardReserveBytes = 24ULL * 1024 * 1024',
    'kMiniAppGuardPredictionSeconds = 0.25',
    'headroom - kMiniAppGuardReserveBytes',
    'kMiniAppGuardEmergencyFloorBytes = 4ULL * 1024 * 1024',
    'kMiniAppGuardImmediateFloorBytes = 2ULL * 1024 * 1024',
    'kMiniAppGuardRecoveryHeadroomBytes = 32ULL * 1024 * 1024',
    'kMiniAppGuardRecoverySeconds = 2.0')) {
    if (!$guardSource.Contains($token)) { throw "Missing measured guard experiment: $token" }
}
if ($guardSource.Contains('headroom <= limit / 8') -or
    $hostSource.Contains('MiniOutcomeReason::GuardEighth')) {
    throw 'The old one-eighth quota threshold must not report a current guard reason.'
}
foreach ($token in @('EvaluateMiniAppGuard(usage, limit, projectedGrowth,',
    'host.api().memory_pressure(3);', 'MiniAppGuardAction::StopEmergency',
    'MiniOutcomeReason::GuardHardFloor', 'memory_guard_recovery_started',
    'memory_guard_recovered', 'floor_mib=4 horizon_ms=250 recovery_ms=',
    'action=observe')) {
    if (!$hostSource.Contains($token)) { throw "Missing guard observation contract: $token" }
}
$reportStart = $hostSource.IndexOf('void ReportMemoryPressure(')
$reportEnd = $hostSource.IndexOf('// Device Portal reports zero CPU usage', $reportStart)
if ($reportStart -lt 0 -or $reportEnd -le $reportStart) { throw 'Missing pressure handler.' }
$report = $hostSource.Substring($reportStart, $reportEnd - $reportStart)
if ($report -match '\b(?:Fail|ReportMemoryPressureFailure)\s*\(' -or
    $report.Contains('memoryPressureFailure = true') -or $report.Contains('action=stop')) {
    throw 'Quota observation must not close a live Mini App.'
}
foreach ($token in @('--vw-gpu=off','--vw-present=bitmap','--vw-small-data-pipes','params.switches = "--vw-raster=cpu";')) {
    if ($hostSource.Contains($token)) { throw "Unexpected forced browser policy: $token" }
}
if (!$viewHeader.Contains('property bool MemoryPressureFailure') -or
    !$viewSource.Contains('MiniIsMemoryPressureFailure(reinterpret_cast<void*>(handle_))')) {
    throw 'Missing managed failure reason'
}

$page = [IO.File]::ReadAllText((Join-Path $root 'Amugram/Views/MiniAppPage.cs'))
foreach ($token in @('var memoryPressure = view.MemoryPressureFailure;', '_errorText.Text = Strings.Resources.MiniAppMemoryLimit;', 'OpenMiniAppRenderer(_origin);')) {
    if (!$page.Contains($token)) { throw "Missing retry contract: $token" }
}
$browser = Get-Content (Join-Path $PSScriptRoot 'venetium-miniapp/overlay/venetium_w10m/browser/vw_browser.cc') -Raw
foreach ($token in @('++tab_generation_;', 'if (!tabs_.empty() || generation != tab_generation_)',
    'base::BindOnce(&VwBrowser::ReclaimClosedMiniApp', 'weak_factory_.GetWeakPtr(), tab_generation_')) {
    if (!$browser.Contains($token)) { throw "Missing delayed release guard: $token" }
}
$failed = $page.Substring($page.IndexOf('private void NativeStartupFailed()'))
$cancel = $failed.IndexOf('CancelMiniAppPendingActions();')
if ($cancel -le $failed.IndexOf('_nativeView = null;') -or $cancel -ge $failed.IndexOf('view.Close();')) {
    throw 'Revoke prompt ownership before closing the failed view.'
}
Write-Output 'PASS: native quota observation preserves rendering, display scale and JIT.'
