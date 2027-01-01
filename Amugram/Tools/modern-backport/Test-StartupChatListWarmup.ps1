$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../../Amugram'
$service = [IO.File]::ReadAllText((Join-Path $root 'Services/ProtoService.ChatList.cs'))
$viewModel = [IO.File]::ReadAllText((Join-Path $root 'ViewModels/ChatsViewModel.cs'))
$page = [IO.File]::ReadAllText((Join-Path $root 'Views/MainPage.xaml.cs'))
$warm = [regex]::Match($service, '(?s)private Task WarmMainChatListAsync\(\)(.*?)private async Task<Chats> GetChatListAsyncImpl').Groups[1].Value
if ($warm -notmatch 'GetChatListAsync\(new ChatListMain\(\), 0, 1\)' -or $warm -match '0, 20') {
    throw 'Cold warmup must request only the first row'
}
if ($service -notmatch '(?s)if \(knownSlice != null\)\s*\{\s*if \(!ownsLoad && pendingLoad != null && retryShared\)\s*_ = ContinueChatListLoadAsync\(pendingLoad.Task, chatList, offset, limit\);\s*return knownSlice;' -or
    $service -notmatch '(?s)private async Task ContinueChatListLoadAsync.*?if \(await pending.ConfigureAwait\(false\) is Ok\).*?GetChatListAsyncImpl') {
    throw 'Cached callers must return immediately and resume a larger request after a successful shared load'
}
if ($service -notmatch 'if \(error.Code == 404\)' -or
    $service -notmatch 'catch \(Exception ex\)\s*\{\s*response = new Error\(500, ex.Message\);' -or
    $viewModel -notmatch '(?s)if \(showCached && Count > 0\)\s*_startupInitialLoadDeferred = true;\s*else\s*_ = LoadMoreItemsCoreAsync\(\);' -or
    $page -notmatch 'ViewModel\?\.Chats\?\.Items\?\.ReleaseStartupInitialLoad\(\);') {
    throw 'Empty, offline, cached or first-row release fallback changed'
}
'Startup chat warmup guards verified.'
