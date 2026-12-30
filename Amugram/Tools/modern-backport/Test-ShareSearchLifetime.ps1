$ErrorActionPreference = 'Stop'
$source = Get-Content -Raw (Join-Path $PSScriptRoot '../../Amugram/Views/Popups/SharePopup.xaml.cs')
if ($source -notmatch 'await items\.LoadMoreItemsAsync\(2\);\s*if \(!ReferenceEquals\(ViewModel.Search, items\) \|\| !string.Equals\(SearchField.Text, items.Query\)\)\s*return;\s*await items\.LoadMoreItemsAsync\(3\);') {
    throw 'Obsolete share searches must stop before the public search phase'
}
