param()
$ErrorActionPreference = 'Stop'
$source = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Views/MainPage.xaml.cs'))
$start = $source.IndexOf('private static string GetArchivePreviewSnapshot(')
$end = $source.IndexOf('private void InitializeAuthorizedStartupWork()', $start)
if ($start -lt 0 -or $end -le $start) { throw 'Archive snapshot helper not found.' }
$snapshot = $source.Substring($start, $end - $start)
foreach ($field in @('PeekChatList(archive, 6)', 'count.UnreadCount', 'count.TotalCount',
    'Strings.Resources.ArchivedChats', 'chat.Title', 'chat.IsUnread()', 'ListViewItemForegroundSelected')) {
    if (!$snapshot.Contains($field)) { throw "Rendered input absent from snapshot: $field" }
}
$start = $source.IndexOf('private void RequestArchivePreviewUpdate()')
$end = $source.IndexOf('private static string GetArchivePreviewSnapshot(', $start)
$update = $source.Substring($start, $end - $start)
foreach ($field in @('snapshot != null', 'snapshot == _archivePreviewSnapshot',
    'ReferenceEquals(service, _archivePreviewSnapshotService)',
    'ReferenceEquals(brush, _archivePreviewSnapshotBrush)', 'ActualTheme == _archivePreviewSnapshotTheme',
    'ArchivedChats.UpdateChatList(service, ViewModel.Chats, new ChatListArchive())')) {
    if (!$update.Contains($field)) { throw "Archive update guard absent: $field" }
}
if (!$source.Contains('_archivePreviewSnapshot = null;')) { throw 'Snapshot must be cleared on unload.' }
'PASS: archive preview skips unchanged rendered inputs and invalidates on unload.'
