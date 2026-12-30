$ErrorActionPreference = 'Stop'
$source = Get-Content -Raw (Join-Path $PSScriptRoot '../../Amugram/Views/MainPage.xaml.cs')
$start = $source.IndexOf('private async void Search_TextChanged(')
$end = $source.IndexOf('private void SearchReset()', $start)
if ($start -lt 0 -or $end -lt 0) { throw 'Search handlers not found' }
$handler = $source.Substring($start, $end - $start)
foreach ($fragment in @('var revision = ++_searchRevision', 'var query = SearchField.Text',
    'await top.LoadMoreItemsAsync(0);', 'revision != _searchRevision', 'tab != SelectedRootTab',
    'SearchChatsCollection(ViewModel.ProtoService, query')) {
    if (!$handler.Contains($fragment)) { throw "Missing search lifetime guard $fragment" }
}
if ($handler -notmatch 'await top\.LoadMoreItemsAsync\(0\);\s*if \(revision != _searchRevision') {
    throw 'Stale top-chat requests can replace newer search results'
}
if ($source -notmatch 'private void SearchReset\(\)\s*\{\s*\+\+_searchRevision') {
    throw 'Reset must invalidate pending searches'
}
Write-Output 'Search revision lifetime checks passed'
