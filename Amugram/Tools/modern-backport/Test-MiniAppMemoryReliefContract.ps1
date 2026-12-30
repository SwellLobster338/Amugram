$ErrorActionPreference = 'Stop'
function Read-Source($path) { Get-Content (Join-Path $PSScriptRoot "../../Amugram/$path") -Raw }
$navigation = Read-Source 'Navigation/Services/NavigationService.cs'
$page = Read-Source 'Views/MiniAppPage.cs'
$playback = Read-Source 'Controls/InlineEmojiPlayback.cs'
$prepare = $navigation.IndexOf('MiniAppPage.PrepareMemoryForNavigation();')
$navigate = $navigation.IndexOf('FrameFacade.Navigate(page, parameter, infoOverride)', $prepare)
if ($prepare -lt 0 -or $navigate -lt $prepare) { throw 'Cache relief must precede frame navigation.' }
foreach ($token in @('MemoryManager.AppMemoryUsageLimit', 'MemoryManager.AppMemoryUsage',
    'if (!NeedsMemoryRelief()) return;', 'PlaceholderHelper.ClearAvatarCache();',
    'CustomEmojiInlineHelper.ClearCache();', 'AcquireMiniAppMemoryScope();',
    'Unloaded += PageUnloaded;', 'Unloaded -= PageUnloaded;',
    'finally', 'ReleaseMiniAppMemoryScope();', 'InlineEmojiPlayback.SuspendForMiniApp()')) {
    if (!$page.Contains($token)) { throw "Missing Mini App memory contract: $token" }
}
$collect = $page.IndexOf('GC.Collect();')
$before = $page.IndexOf('miniapp.memory.collect.before')
$after = $page.IndexOf('miniapp.memory.collect.after')
if ($before -lt 0 -or $collect -le $before -or $after -le $collect -or
    !$page.Contains('usage < limit / 5 * 2') -or !$page.Contains('ReclaimMemoryBeforeEngine();')) {
    throw 'Constrained navigation must collect once before engine creation with budget diagnostics.'
}
foreach ($token in @('SuspendForMiniApp()', '_miniAppSuspensions++', '_miniAppSuspensions--',
    '_miniAppSuspensions == 0 &&', 'if (_disposed) return;')) {
    if (!$playback.Contains($token)) { throw "Missing playback suspension contract: $token" }
}
Write-Output 'PASS: constrained Mini App navigation clears reclaimable caches and restores independent playback suppression.'
