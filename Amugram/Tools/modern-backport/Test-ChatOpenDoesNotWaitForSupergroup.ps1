$ErrorActionPreference = 'Stop'

$sourcePath = Join-Path $PSScriptRoot '../../Amugram/Common/TLNavigationService.cs'
$source = Get-Content -LiteralPath $sourcePath -Raw

function Get-MethodBody([string]$Text, [string]$Signature) {
    $start = $Text.IndexOf($Signature, [StringComparison]::Ordinal)
    if ($start -lt 0) { throw "Method was not found: $Signature" }
    $open = $Text.IndexOf('{', $start)
    $depth = 0
    for ($i = $open; $i -lt $Text.Length; $i++) {
        if ($Text[$i] -eq '{') { $depth++ }
        elseif ($Text[$i] -eq '}') {
            $depth--
            if ($depth -eq 0) { return $Text.Substring($open, $i - $open + 1) }
        }
    }
    throw "Method body is unterminated: $Signature"
}

$navigate = Get-MethodBody $source 'public async void NavigateToChat(Chat chat,'
$deferredRequest = $navigate.IndexOf('pendingSupergroupLookup = GetSupergroupLookup(super.SupergroupId)', [StringComparison]::Ordinal)
$normalNavigation = $navigate.IndexOf('Navigate(target, parameter, state)', [StringComparison]::Ordinal)
$forumNavigation = $navigate.IndexOf('Navigate(typeof(ForumTopicsPage), chat.Id, state)', [StringComparison]::Ordinal)
$deferredAwait = $navigate.IndexOf('await pendingSupergroupLookup', [StringComparison]::Ordinal)
if ($deferredRequest -lt 0 -or $normalNavigation -lt 0 -or $forumNavigation -lt 0 -or $deferredAwait -lt 0) {
    throw 'The cache-miss lookup, both normal route families, and deferred response path must remain explicit.'
}
if ($deferredRequest -gt $normalNavigation -or $deferredRequest -gt $forumNavigation -or $normalNavigation -gt $deferredAwait -or $forumNavigation -gt $deferredAwait) {
    throw 'A normal chat/forum first navigation must happen before the cache-miss supergroup response is awaited.'
}
if (-not $navigate.Contains('if (supergroup == null && !separateWindow)') -or -not $navigate.Contains('supergroup = await _protoService.SendAsync(new GetSupergroup')) {
    throw 'Separate-window routing must preserve the awaited restriction check.'
}
if (-not $navigate.Contains('!IsCurrentChatDestination(chat.Id, thread, scheduled, chat.ViewAsTopics')) {
    throw 'A late restriction result must be discarded when another destination is current.'
}
$destination = Get-MethodBody $source 'private bool IsCurrentChatDestination('
foreach ($required in @('Frame.Content?.GetType() == expectedType', 'Equals(CurrentPageParam, expectedParameter)', 'typeof(ForumTopicsPage)', 'typeof(ChatThreadPage)', 'typeof(ChatScheduledPage)')) {
    if (-not $destination.Contains($required)) { throw "Stale-route validation is missing: $required" }
}
$restrictionCall = $navigate.IndexOf('await ShowDeferredChatRestrictionAsync(reason', [StringComparison]::Ordinal)
if ($restrictionCall -lt $deferredAwait) { throw 'Deferred peer restriction UI must follow the metadata response.' }
$restriction = Get-MethodBody $source 'private async Task ShowDeferredChatRestrictionAsync('
$popup = $restriction.IndexOf('await MessagePopup.ShowAsync(reason', [StringComparison]::Ordinal)
$guardBeforePopup = $restriction.IndexOf('if (!IsCurrentChatDestination(', [StringComparison]::Ordinal)
$guardAfterPopup = $restriction.IndexOf('if (IsCurrentChatDestination(', $popup, [StringComparison]::Ordinal)
$backCheck = $restriction.IndexOf('Frame.CanGoBack', $guardAfterPopup, [StringComparison]::Ordinal)
$goBack = $restriction.IndexOf('Frame.GoBack()', $backCheck, [StringComparison]::Ordinal)
if ($guardBeforePopup -lt 0 -or $popup -lt $guardBeforePopup -or $guardAfterPopup -lt $popup -or $backCheck -lt $guardAfterPopup -or $goBack -lt $backCheck) {
    throw 'Deferred restriction must verify the target before showing a popup and recheck it plus CanGoBack after the popup before returning.'
}

$lookup = Get-MethodBody $source 'private Task<BaseObject> GetSupergroupLookup('
foreach ($required in @('_supergroupLookups.TryGetValue(id, out var existing)', 'return existing', '_protoService.SendAsync(new GetSupergroup(id))', '_supergroupLookups[id] = lookup', 'RemoveCompletedLookupAsync(id, lookup)')) {
    if (-not $lookup.Contains($required)) { throw "Shared lookup contract missing: $required" }
}
$cleanup = Get-MethodBody $source 'private async Task RemoveCompletedLookupAsync('
foreach ($required in @('await lookup', 'finally', 'ReferenceEquals(current, lookup)', '_supergroupLookups.Remove(id)')) {
    if (-not $cleanup.Contains($required)) { throw "Lookup cleanup contract missing: $required" }
}
Write-Output 'PASS: cached supergroup checks stay synchronous; cache-miss metadata starts without delaying normal first navigation; late restrictions are stale-guarded before and after the popup and only return when a back entry exists.'
