param()
$ErrorActionPreference = 'Stop'
$source = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Services/ProtoService.ChatList.cs'))
$proto = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Services/ProtoService.cs'))
$start = $source.IndexOf('private async Task WarmMainChatListAsync()')
$end = $source.IndexOf('private async Task<Chats> GetChatListAsyncImpl(', $start)
if ($start -lt 0 -or $end -le $start) { throw 'Warmup missing.' }
$warm = $source.Substring($start, $end - $start)
$first = $warm.IndexOf('GetChatListAsync(main, 0, 1)')
$tail = $warm.IndexOf('GetChatListAsync(main, 0, 20)')
if ($first -lt 0 -or $tail -le $first -or !$warm.Contains('_loadingChatLists.TryGetValue') -or !$warm.Contains('is Ok')) {
    throw 'Warmup must wait for the shared first load before filling the page.'
}
if (!$proto.Contains('_ = WarmMainChatListAsync();')) { throw 'Ready must start warmup.' }
foreach ($contract in @('!ownsLoad && retryShared && result is Ok',
    'GetChatListAsyncImpl(chatList, offset, limit, false, false)',
    'Math.Min(missing, 100)', 'coveredBefore + count',
    'ReferenceEquals(current, pendingLoad)', 'pendingLoad.TrySetResult(response)')) {
    if (!$source.Contains($contract)) { throw "Shared load contract missing: $contract" }
}
'PASS: two-phase warmup and bounded shared-load retry contracts are present.'
