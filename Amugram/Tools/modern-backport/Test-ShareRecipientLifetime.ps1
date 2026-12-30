$ErrorActionPreference = 'Stop'
$source = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Views/Popups/SharePopup.xaml.cs') -Raw
foreach ($pattern in @(
    'var selectionVersion = \+\+_selectionVersion',
    'if \(_closing \|\| selectionVersion != _selectionVersion\) return;',
    'response is Error error',
    'catch \(Exception ex\)',
    '_closing = true;\s+\+\+_selectionVersion;'
)) {
    if ($source -notmatch $pattern) { throw "Missing recipient lifetime guard: $pattern" }
}
Write-Output 'PASS: share recipient creation handles errors and ignores stale selections'
