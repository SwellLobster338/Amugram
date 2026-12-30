$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../../Amugram'
[xml]$page = Get-Content -Raw (Join-Path $root 'Views/MainPage.xaml')
$code = Get-Content -Raw (Join-Path $root 'Views/MainPage.xaml.cs')
# Use namespace agnostic lookup because this is a source contract test.
$tabs = @($page.SelectNodes('//*[local-name()="TopNavView" and (@*[local-name()="Name"]="ChatFilters" or @*[local-name()="Name"]="ChatFiltersSide")]'))
if ($tabs.Count -ne 2) { throw 'Both main and side chat folder navigation controls must remain available.' }
foreach ($tab in $tabs) {
    if ($tab.HasAttribute('ItemClick') -or $tab.HasAttribute('IsItemClickEnabled')) {
        throw "Folder navigation '$($tab.GetAttribute('Name'))' must have a single selection route; the extra ItemClick route reruns page selection and list reconnection."
    }
    if ($tab.GetAttribute('SelectionChanged') -ne 'ChatFilter_SelectionChanged') {
        throw "Folder navigation '$($tab.GetAttribute('Name'))' must retain the shared selection route."
    }
}
if ($code -match 'ChatFilter_ItemClick' -or ([regex]::Matches($code, 'SelectFolderPage\(filter\);')).Count -ne 1) {
    throw 'Folder page selection must be routed only from ChatFilter_SelectionChanged.'
}
if ($code -notmatch 'private void ChatFilter_SelectionChanged' -or $code -notmatch 'SelectFolderPage\(filter\);') {
    throw 'Folder selection change no longer routes the selected folder to its page.'
}
Write-Output 'Chat folder single-selection route passed'
