$ErrorActionPreference = 'Stop'
$native = Join-Path $PSScriptRoot '../../Amugram.Native.Venetium'
$header = Get-Content (Join-Path $native 'MiniAllocationSummary.h') -Raw
$scanner = Get-Content (Join-Path $native 'MiniAllocationSummary.cpp') -Raw
$hostSource = Get-Content (Join-Path $native 'MiniHost.cpp') -Raw
foreach ($token in 'committedByTypeProtection[3][6]', 'reservedByType[3]', 'guardedByType[3]', 'largestAllocations[4]') {
    if (!$header.Contains($token)) { throw "Missing summary field: $token" }
}
foreach ($token in 'case MEM_PRIVATE: return 0', 'case MEM_MAPPED: return 1', 'case MEM_IMAGE: return 2',
    'region.State == MEM_COMMIT', 'region.State == MEM_RESERVE', 'ProtectionIndex(region.Protect)',
    'FinishTypedGroup(result, typedGroup)') {
    if (!$scanner.Contains($token)) { throw "Missing scan contract: $token" }
}
foreach ($token in 'pressure_pages', 'pressure_allocations', 'summary.largestAllocations') {
    if (!$hostSource.Contains($token)) { throw "Missing numeric trace: $token" }
}
Write-Output 'PASS: bounded numeric allocation diagnostics contract.'
