$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../../Amugram'
$source = Get-Content -Raw (Join-Path $root 'Views/ChatsPage.xaml.cs')
$start = $source.IndexOf('private void ChatsList_ChoosingItemContainer(')
$end = $source.IndexOf('#region Context menu', $start)
if ($start -lt 0 -or $end -lt 0) { throw 'Container preparation handler missing' }
$prepare = $source.Substring($start, $end - $start)
if ($prepare -notmatch 'ContextRequested -= Chat_ContextRequested;\s*args\.ItemContainer\.ContextRequested \+= Chat_ContextRequested;') {
    throw 'Recycled chat containers must retain exactly one context handler'
}
$start = $source.IndexOf('private void Chat_ContextRequested(')
$end = $source.IndexOf('var position = chat.GetPosition', $start)
if ($start -lt 0 -or $end -lt 0) { throw 'Chat context handler missing' }
$resolve = $source.Substring($start, $end - $start)
if ($resolve -notmatch 'var itemContainer = element as ListViewItem;\s*var chat = itemContainer\?\.Tag as Chat;' -or
    $resolve -notmatch 'ItemFromContainer\(itemContainer\) as Chat' -or
    $resolve -notmatch 'if \(chat == null\)\s*\{\s*return;') {
    throw 'Context menu must resolve the recycled row chat safely'
}
$handlerEnd = $source.IndexOf('private async void AppendFolderMenuAsync(', $start)
if ($handlerEnd -lt 0) { throw 'Deferred folder menu helper missing' }
$handler = $source.Substring($start, $handlerEnd - $start)
$handled = $handler.IndexOf('args.Handled = true;')
$show = $handler.IndexOf('args.ShowAt(flyout, element);')
$lookup = $handler.IndexOf('GetChatListsToAddChat')
if ($handled -lt 0 -or $show -lt 0 -or ($lookup -ge 0 -and $lookup -lt $show)) {
    throw 'Context request must be consumed and shown before folder lookup'
}
$append = $source.Substring($handlerEnd, $source.IndexOf('private bool DialogMark_Loaded', $handlerEnd) - $handlerEnd)
if ($append -notmatch 'await viewModel\.ProtoService\.SendAsync\(new GetChatListsToAddChat' -or
    $append -notmatch '!flyout\.IsOpen') {
    throw 'Folder actions must be added after lookup only while the menu remains open'
}
Write-Output 'Recycled chat context menu checks passed'
