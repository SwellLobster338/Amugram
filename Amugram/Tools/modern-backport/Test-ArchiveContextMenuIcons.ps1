$ErrorActionPreference = 'Stop'
$source = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Views/MainPage.xaml.cs') -Raw
$match = [regex]::Match($source, '(?s)private void ArchivedChats_ContextRequested\(.*?(?=private async void ToggleArchive\()')
if (!$match.Success) { throw 'Archive context menu not found' }
$menu = $match.Value
foreach ($pattern in @(
    'AccDescrExpandPanel, new FontIcon \{ FontFamily = new FontFamily\("Segoe MDL2 Assets"\), Glyph = "\\uE70D"',
    'AccDescrCollapsePanel, new FontIcon \{ FontFamily = new FontFamily\("Segoe MDL2 Assets"\), Glyph = "\\uE70E"',
    'FilterMarkAsReadCommand, Strings.Resources.MarkAllAsRead, new FontIcon \{ FontFamily = new FontFamily\("Segoe MDL2 Assets"\), Glyph = "\\uE73E"',
    'new RelayCommand\(ToggleArchive\)'
)) {
    if ($menu -notmatch $pattern) { throw "Missing archive menu pattern: $pattern" }
}
'Archive context menu icons PASS'
