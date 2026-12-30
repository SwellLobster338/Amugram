$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$source = Get-Content (Join-Path $root 'Amugram.Native.Venetium/MiniHost.cpp') -Raw
function Require-Source([string]$Pattern) {
    if ($source -notmatch $Pattern) { throw "Missing quota pressure contract: $Pattern" }
}
Require-Source 'MemoryManager::AppMemoryUsage\(\)'
Require-Source 'MemoryManager::AppMemoryUsageLimit\(\)'
Require-Source 'memory_pressure\(level\)'
Require-Source 'memoryTimer.Interval\(std::chrono::milliseconds\(500\)\)'
Require-Source 'current == active'
Require-Source 'StopMemorySampling\(keep\)'
Require-Source 'StopMemorySampling\(s\)'
Require-Source 'std::chrono::seconds\(10\)'
Require-Source 'memoryTimerSubscribed = false'
Require-Source '(?s)if \(!host.Start\(params\)\).*?StartMemorySampling\(keep\)'
Require-Source 'ThreadPoolTimer::CreatePeriodicTimer'
Require-Source 'ticks->fetch_add\(1\) % 20'
Require-Source 'std::chrono::milliseconds\(100\)'
Require-Source 'SendMemoryStatus\(enabled, status, samples\)'
Require-Source 'CollectAllocationSummary\(\*enabled\)'
Require-Source 'statusTimer.Cancel\(\)'
Require-Source 'sink\(megabytes\(largest\)'
# The worker queues one check, with no view access until the dispatcher validates
# the session and samples the actual quota again. The old timer remains active.
Require-Source 'queued->exchange\(true\)'
Require-Source 'CoreDispatcherPriority::High'
Require-Source '(?s)\[owner, enabled, queued\].*?if \(!enabled->load\(\)\) return;.*?owner.lock\(\).*?current != active.*?ShouldStopMiniApp\(now, quota, 0\).*?ReportMemoryPressure\(current\)'
$allocationSource = Get-Content (Join-Path $root 'Amugram.Native.Venetium/MiniAllocationSummary.cpp') -Raw
if ($allocationSource -notmatch 'VirtualQuery\(') { throw 'Missing allocation region scan.' }
if ($source -match 'AppMemoryUsageIncreased\(') {
    throw 'Mini App quota sampling must not subscribe to OS memory events.'
}
Write-Output 'PASS: Mini App quota pressure is bounded and stopped on failure or close.'