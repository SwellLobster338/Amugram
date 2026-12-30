$ErrorActionPreference = 'Stop'
$view = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Controls/MasterDetailView.cs') -Raw
$panel = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Controls/MasterDetailPanel.cs') -Raw
foreach ($token in @('AdaptivePanel.FullWidthDetail = e.SourcePageType == typeof(MiniAppPage);',
    'AdaptivePanel.FullWidthDetail = DetailFrame.CurrentSourcePageType == typeof(MiniAppPage);',
    'if (AdaptivePanel.FullWidthDetail)', 'MasterPresenter.Visibility = Visibility.Collapsed;')) {
    if (!$view.Contains($token)) { throw "Missing host navigation contract: $token" }
}
foreach ($token in @('public bool FullWidthDetail', 'InvalidateMeasure();', 'InvalidateArrange();',
    'FullWidthDetail ? 0 : 8')) {
    if (!$panel.Contains($token)) { throw "Missing panel layout contract: $token" }
}
if ([regex]::Matches($panel, 'if \(FullWidthDetail\)\s*\{\s*result = 0;').Count -ne 2) {
    throw 'Full-width detail must use zero master width in both measure and arrange.'
}
Write-Output 'PASS: Mini App host occupies the full detail width and restores split layout on navigation.'
