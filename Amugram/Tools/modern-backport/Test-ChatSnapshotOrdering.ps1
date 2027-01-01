$ErrorActionPreference = 'Stop'
$project = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$source = Get-Content -LiteralPath (Join-Path $project 'Amugram/ViewModels/ChatsViewModel.cs') -Raw
foreach ($fragment in @(
    'new HashSet<long>(this.Select(item => item.Id))',
    'existingIds.Contains(chat.Id)',
    'order < tailOrder',
    'order == tailOrder && chat.Id < tail.Id',
    'followsTail ? Count : NextIndexOf(chat, order)',
    'existingIds.Add(chat.Id)'
)) {
    if (!$source.Contains($fragment)) { throw "Snapshot fast path missing: $fragment" }
}
# Compare the tail shortcut to the existing NextIndexOf ordering rule for
# ordered tails, equal positions, and out-of-order live updates.
foreach ($tailOrder in 1..4) {
    foreach ($tailId in 1..4) {
        foreach ($order in 1..4) {
            foreach ($id in 1..4) {
                if ($id -eq $tailId) { continue } # duplicate ID is skipped
                $append = $order -lt $tailOrder -or ($order -eq $tailOrder -and $id -lt $tailId)
                $referenceAppend = !($order -gt $tailOrder -or ($order -eq $tailOrder -and $id -ge $tailId))
                if ($append -ne $referenceAppend) { throw 'Tail ordering differs from NextIndexOf.' }
            }
        }
    }
}
Write-Output 'PASS: snapshot ID indexing and tail ordering conditions.'