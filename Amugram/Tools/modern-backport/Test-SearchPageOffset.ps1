$ErrorActionPreference = 'Stop'
$source = Get-Content -Raw (Join-Path $PSScriptRoot '../../Amugram/Collections/SearchChatMessagesCollection.cs')
foreach ($required in @(
    'Math.Min(count, 100u)',
    'fromMessageId == 0 ? 0 : -((limit - 1) / 2)',
    'fromMessageId, offset, limit, _filter'
)) {
    if (!$source.Contains($required)) { throw "Missing search offset contract: $required" }
}
foreach ($limit in @(1, 2, 30, 49, 100)) {
    $offset = -[int][Math]::Floor(($limit - 1) / 2)
    if ($offset -gt 0 -or $limit -le -$offset) { throw 'Invalid TDLib search offset.' }
}
Write-Output 'PASS: anchored search pages satisfy the TDLib offset and limit contract.'
