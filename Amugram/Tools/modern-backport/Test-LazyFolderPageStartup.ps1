$ErrorActionPreference = 'Stop'
$sourcePath = Join-Path $PSScriptRoot '../../Amugram/Views/MainPage.xaml.cs'
$source = [IO.File]::ReadAllText($sourcePath)

function Extract-Method([string]$Text, [string]$Signature) {
    $start = $Text.IndexOf($Signature, [StringComparison]::Ordinal)
    if ($start -lt 0) { throw "Missing method: $Signature" }
    $open = $Text.IndexOf('{', $start)
    if ($open -lt 0) { throw "Missing method body: $Signature" }
    $depth = 1
    for ($end = $open + 1; $depth -gt 0 -and $end -lt $Text.Length; $end++) {
        if ($Text[$end] -eq '{') { $depth++ }
        elseif ($Text[$end] -eq '}') { $depth-- }
    }
    if ($depth -ne 0) { throw "Unclosed method body: $Signature" }
    return $Text.Substring($start, $end - $start)
}

$rebuild = Extract-Method $source 'private void RebuildFolderPager()'
$selection = Extract-Method $source 'private void FolderPager_SelectionChanged('
$loaded = Extract-Method $source 'private void OnLoaded('

if ($rebuild.Contains('new ChatsPage')) { throw 'Folder pages are still constructed during initial pager rebuild.' }
if (!$rebuild.Contains('FolderPager.Items.Add(new PivotItem())')) { throw 'Folder tabs no longer retain their pivot slots.' }
if (!$rebuild.Contains('_homeChatsList.ItemsSource = ViewModel.Chats.GetFolderItems(first)')) { throw 'Home chat list was removed from startup binding.' }
if (!$selection.Contains('if (page == null && filter != null)')) { throw 'Selected folder is not materialized lazily.' }
if (!$selection.Contains('page = new ChatsPage')) { throw 'Selected folder page constructor is missing.' }
if (!$selection.Contains('DisplayedChatList = filter.ChatList')) { throw 'Selected folder list is not bound to its own chat list.' }
if (!$selection.Contains('item.Content = page')) { throw 'Materialized page is not cached in its pivot item.' }
if (!$selection.Contains('page.SetBinding(ChatsListView.SelectionMode2Property')) { throw 'Folder selection-mode binding was lost.' }
if (!$selection.Contains('ChatsList = page')) { throw 'Selected folder page is not connected as the active chat list.' }
if (!$loaded.Contains('if (!_folderPagerInitialized)') -or !$loaded.Contains('else') -or !$loaded.Contains('FolderPager_SelectionChanged(FolderPager, null)')) { throw 'Loaded page does not refresh selection on re-entry.' }
if ($loaded -match '(?s)if \(!_folderPagerInitialized\).*?RebuildFolderPager\(\);\s*FolderPager_SelectionChanged\(FolderPager, null\);') { throw 'Initial load repeats the selection update already performed by RebuildFolderPager.' }
$reconnects = [regex]::Matches($loaded, 'ReconnectChatList\(\);')
if ($reconnects.Count -ne 1 -or $loaded -notmatch '(?s)if \(wasUnloaded\).*?ReconnectChatList\(\);') { throw 'Only the W10M cached-page recovery path should force an extra chat-list reconnection.' }
$markers = @(
    'StartupDiagnostics.Stage(_unloaded ? "Main.loaded.begin:reentry" : "Main.loaded.begin:cold");',
    'StartupDiagnostics.Stage("Main.loaded.folderSelection.begin");',
    'StartupDiagnostics.Stage("Main.loaded.folderSelection.done");',
    'StartupDiagnostics.Stage("Main.loaded");',
    'StartupDiagnostics.Stage("Main.loaded.reconnectAfterUnload.begin");',
    'ReconnectChatList();',
    'StartupDiagnostics.Stage("Main.loaded.reconnectAfterUnload.done");'
)
$last = -1
foreach ($marker in $markers) {
    $position = $loaded.IndexOf($marker, [StringComparison]::Ordinal)
    if ($position -lt 0) { throw "Missing bounded MainPage load marker or reconnection: $marker" }
    if ($position -le $last) { throw "MainPage load markers are out of order at: $marker" }
    $last = $position
}
if ($loaded.IndexOf('StartupDiagnostics.Stage(_unloaded ?', [StringComparison]::Ordinal) -gt $loaded.IndexOf('var wasUnloaded = _unloaded;', [StringComparison]::Ordinal)) { throw 'The entry marker must record cold load versus re-entry before lifecycle state is reset.' }

'PASS: initial load avoids duplicate folder selection/list attachment; ordered entry, folder selection, loaded, and cached-page recovery markers bracket the existing lifecycle; folder pages remain lazy.'
