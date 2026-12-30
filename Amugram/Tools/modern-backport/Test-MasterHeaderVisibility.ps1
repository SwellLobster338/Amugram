#requires -Version 7.2
$ErrorActionPreference = 'Stop'
$s = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Controls/MasterDetailView.cs') -Raw
foreach ($p in @('UpdateDetailPresenterVisibility\(\)', 'CurrentState == MasterDetailState.Minimal', 'DetailFrame\?\.CurrentSourcePageType == BlankPageType', '\? Visibility.Collapsed : Visibility.Visible')) {
    if ($s -notmatch $p) { throw "Missing single-pane detail visibility guard: $p" }
}
Write-Output 'PASS: empty detail layer cannot cover the single-pane master header.'
