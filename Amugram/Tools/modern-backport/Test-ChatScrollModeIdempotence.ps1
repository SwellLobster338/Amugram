#requires -Version 7.2
$ErrorActionPreference = 'Stop'
$source = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Controls/Chats/ChatListView.cs') -Raw
foreach ($mode in @('KeepItemsInView','KeepLastItemInView')) {
    $pattern = "if \(panel.ItemsUpdatingScrollMode != ItemsUpdatingScrollMode.$mode\)\s*\{\s*panel.ItemsUpdatingScrollMode = ItemsUpdatingScrollMode.$mode;"
    if ($source -notmatch $pattern) { throw "Missing idempotent scroll mode guard: $mode" }
}
if ($source -match 'Setting scroll mode to KeepLastItemInView') { throw 'Per-scroll debug logging remains.' }
Write-Output 'PASS: repeated scroll events do not reassign the same panel mode.'
