$ErrorActionPreference = 'Stop'
$source = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Controls/CustomEmojiInlineHelper.cs') -Raw

function Assert-SourceMatch([string] $Text, [string] $Pattern, [string] $Message) {
    if ($Text -notmatch $Pattern) { throw $Message }
}

$loadStart = $source.IndexOf('public static async void LoadAsync(')
$fetchStart = $source.IndexOf('private static async Task FetchStickersAsync(')
$applyStart = $source.IndexOf('private static async Task ApplyResolvedStickerAsync(')
$end = $source.IndexOf('public static string HideCustomEmojiFallbacks(')
if ($loadStart -lt 0 -or $fetchStart -le $loadStart -or $applyStart -le $fetchStart -or $end -le $applyStart) {
    throw 'Lookup helpers missing or out of order'
}
$load = $source.Substring($loadStart, $fetchStart - $loadStart)
$fetch = $source.Substring($fetchStart, $applyStart - $fetchStart)
$apply = $source.Substring($applyStart, $end - $applyStart)

Assert-SourceMatch $source 'ConditionalWeakTable<IProtoService, StickerLookupCache>' 'Cache must be scoped to the service'
Assert-SourceMatch $source '(?s)public static void ClearCache\(\).*?_stickerCaches = new ConditionalWeakTable' 'ClearCache must detach in-flight caches'
Assert-SourceMatch $load '(?s)lock \(_cacheLock\).*?cache.Pending.TryGetValue\(id, out var completion\).*?cache.Pending\[id\] = completion;.*?owned\[id\] = completion;' 'Missing atomic per-id reservation'
Assert-SourceMatch $load '(?s)if \(owned.Count != 0\).*?FetchStickersAsync\(protoService, cache, owned\)' 'Only owners should start a fetch'
Assert-SourceMatch $load 'ApplyResolvedStickerAsync\(protoService, pair.Key, pair.Value.Task' 'Joined requests must await the shared task'
Assert-SourceMatch $fetch 'GetCustomEmojiStickers\(owned.Keys.ToList\(\)\)' 'Fetch must batch only owned ids'
Assert-SourceMatch $fetch '(?s)finally\s*\{\s*lock \(_cacheLock\).*?cache.Pending.Remove\(pair.Key\);.*?pair.Value.TrySetResult\(sticker\);' 'All pending completions must be cleaned up on failure'
Assert-SourceMatch $fetch 'if \(sticker != null\) cache.Stickers\[pair.Key\] = sticker;' 'Failed lookups must remain retryable'
Assert-SourceMatch $apply '(?s)var sticker = await lookup;.*?await ApplyStickerAsync' 'UI application must resume after lookup'
Write-Output 'Custom emoji lookup deduplication source checks passed.'
