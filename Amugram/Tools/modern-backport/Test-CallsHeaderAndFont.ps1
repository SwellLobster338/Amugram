$ErrorActionPreference = 'Stop'

$app = Join-Path $PSScriptRoot '..\..\Amugram'
$cellXaml = Get-Content -LiteralPath (Join-Path $app 'Controls\Cells\CallCell.xaml') -Raw
$cellCode = Get-Content -LiteralPath (Join-Path $app 'Controls\Cells\CallCell.xaml.cs') -Raw
$mainCode = Get-Content -LiteralPath (Join-Path $app 'Views\MainPage.xaml.cs') -Raw

[xml]$cell = $cellXaml
$display = $cell.SelectSingleNode("//*[@*[local-name()='Name']='DisplayLabel']")
if ($null -eq $display -or $display.HasAttribute('FontFamily')) {
    throw 'Call names must inherit the ordinary UI font instead of an emoji font.'
}
if ($cellCode -notmatch 'var displayName = ConvertCount\(call\);\s*EmojiFontFallback\.ApplySelectedEmoji\(DisplayLabel, displayName\);' -or
    $cellCode -notmatch '(?s)AutomationProperties\.SetName\(CallRowRoot,.*?displayName,') {
    throw 'Call names must use per-emoji fallback and retain the original accessible name.'
}
if ($mainCode -notmatch '(?s)private void UpdateHeader\(\).*?ChatSearchPanel\.Visibility = SelectedRootTab == 2 \|\| _searchHidRootHeader \|\|\s*\(SelectedRootTab == 0 && _chatSearchCompact\) \? Visibility\.Collapsed : Visibility\.Visible;') {
    throw 'The Calls tab must collapse the entire unused search surface.'
}
if ($mainCode -notmatch '(?s)private void Search_LostFocus\(.*?ChatSearchPanel\.Visibility = SelectedRootTab == 2 \|\| \(SelectedRootTab == 0 && _chatSearchCompact\)') {
    throw 'Closing search must not restore an empty search surface on Calls.'
}

Write-Output 'PASS: Calls uses the normal name font with per-emoji fallback and does not reserve an empty search row.'
