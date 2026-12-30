$ErrorActionPreference = 'Stop'

$repo = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$chatListSource = Get-Content -LiteralPath (Join-Path $repo 'Amugram/Services/ProtoService.ChatList.cs') -Raw
$mainPageSource = Get-Content -LiteralPath (Join-Path $repo 'Amugram/Views/MainPage.xaml.cs') -Raw

if ($chatListSource -notmatch '(?s)public bool IsChatListLoaded\(ChatList chatList\).*?_initializedChatLists\.Contains\(id\) \|\| _haveFullChatList\[id\]') {
    throw 'ProtoService must expose completed/fully loaded state for one chat list.'
}
if ($chatListSource -notmatch '(?s)public bool IsChatListLoading\(ChatList chatList\).*?_loadingChatLists\.ContainsKey\(GetIdFromChatList\(chatList\)\)') {
    throw 'ProtoService must expose whether a list request is already in flight.'
}

$prefetchStart = $mainPageSource.IndexOf('private void ScheduleAdjacentFolderPrefetch()')
if ($prefetchStart -lt 0) { throw 'Adjacent folder prefetch scheduler was not found.' }
$prefetchEnd = $mainPageSource.IndexOf('private void PrefetchAdjacentFolders()', $prefetchStart)
if ($prefetchEnd -le $prefetchStart) { throw 'Adjacent folder prefetch callback was not found.' }
$scheduler = $mainPageSource.Substring($prefetchStart, $prefetchEnd - $prefetchStart)
if ($scheduler.IndexOf('IsChatListLoaded(mainList)', [StringComparison]::Ordinal) -lt 0 -or
    $scheduler.IndexOf('PrefetchAdjacentFolders();', [StringComparison]::Ordinal) -lt 0 -or
    $scheduler.IndexOf('IsChatListLoaded(mainList)', [StringComparison]::Ordinal) -gt $scheduler.IndexOf('PrefetchAdjacentFolders();', [StringComparison]::Ordinal)) {
    throw 'Adjacent prefetch must wait until the main list is fully loaded.'
}
if ($scheduler -notmatch '(?s)if \(protoService\.IsChatListLoading\(mainList\)\).*?_folderPrefetchTimer\.Start\(\);') {
    throw 'The prefetch wait must only retry while the main-list request is in flight.'
}

Write-Output 'PASS: adjacent/archive list prefetch waits for the main-list request to finish and avoids idle polling when there is no request.'
