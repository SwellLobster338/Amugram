$ErrorActionPreference = 'Stop'
$root = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$hostSource = Get-Content -Raw (Join-Path $root 'Amugram.Native.Venetium/MiniHost.cpp')
$checks = [ordered]@{
    'Root and children tracked' = 'unordered_set<int32_t> childTabs, authorizedChildren, loadedChildren'
    'Only owned opener accepted' = 'if (!OwnsTab(*s, opener)) return;'
    'Secure origin required for child' = 'secure && MatchesOrigin(url, current->origin)'
    'Selected tab checked on incoming events' = 's->selectedTab != tab'
    'Incoming origin checked' = '!MatchesOrigin(o, s->origin)'
    'Outgoing events use selected authorized tab' = 'const auto target = BridgeTab(*s);'
    'Child removal on close' = 's->authorizedChildren.erase(tab);'
    'Root replacement clears children' = 'SetRootTab(*s, 0);'
    'State replay after selection' = 'SendStoredState(s, BridgeTab(*s));'
}
foreach ($check in $checks.GetEnumerator()) {
    if (-not $hostSource.Contains($check.Value)) { throw "Missing $($check.Key)" }
}
Write-Output 'Mini App child tab source checks PASS'
