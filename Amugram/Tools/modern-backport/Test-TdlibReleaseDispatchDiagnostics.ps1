$ErrorActionPreference = 'Stop'
$source = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Services/ProtoService.cs') -Raw
$onResult = $source.Substring($source.IndexOf('public void OnResult(BaseObject update)'),
    $source.IndexOf('private static int GetRuntimeUpdateCategory') - $source.IndexOf('public void OnResult(BaseObject update)'))
if ($onResult -notmatch '(?s)#if DEBUG \|\| AMUGRAM_DIAGNOSTICS\s+var began = .*?#endif') {
    throw 'Release dispatch still records per-update timing'
}
if ($onResult -notmatch '(?s)#if DEBUG \|\| AMUGRAM_DIAGNOSTICS\s+finally\s*\{.*?#endif') {
    throw 'Dispatch timing cleanup is not restricted to diagnostics'
}
if ($source -notmatch '(?s)#if DEBUG \|\| AMUGRAM_DIAGNOSTICS\s+// ConcurrentDictionary.Count.*?Interlocked.Exchange\(ref _diagCachedChatCount, _chats.Count\);\s*#endif') {
    throw 'Release chat hydration still counts all dictionary buckets'
}
if ($onResult -notmatch 'ProcessResult\(update\)') { throw 'Synchronous dispatch was removed' }
Write-Output 'TDLib release dispatch diagnostic guards verified.'
