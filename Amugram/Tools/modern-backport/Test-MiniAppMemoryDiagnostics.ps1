$ErrorActionPreference = 'Stop'
$source = Get-Content (Join-Path $PSScriptRoot '../../Amugram.Native.Venetium/MiniHost.cpp') -Raw
foreach ($marker in 'MiniAppMemory.txt','native_create','engine_start_before','engine_start_after','tab_navigate_before','tab_navigate_after','native_failure','native_close','pressure_sent_critical','usage=%llu limit=%llu') {
    if (!$source.Contains($marker)) { throw "Missing diagnostic marker: $marker" }
}
if ($source -notmatch 'bucket != s->lastLoggedMemoryBucket') { throw 'Memory samples must be bounded by bucket changes.' }
if (!$source.Contains('GetTickCount64() - samplingStarted >= 30000') -or
    !$source.Contains('usage < limit * 2 / 3') -or !$source.Contains('if (!allowScan) return;')) {
    throw 'Address-space scans must be deferred during startup and low-quota pressure.'
}

$create = $source.IndexOf('static void* MiniCreateImpl')
$trim = if ($create -ge 0) { $source.IndexOf('TrimNativeHeaps(', $create) } else { -1 }
$load = if ($create -ge 0) { $source.IndexOf('host.Load(', $create) } else { -1 }
if (!$source.Contains('HeapOptimizeResources') -or !$source.Contains('HeapSetInformation') -or
    $trim -lt 0 -or $load -le $trim) {
    throw 'Native heap optimization must be available before loading the Mini App engine.'
}

Write-Output 'PASS: Mini App startup and bounded numeric memory diagnostics.'
