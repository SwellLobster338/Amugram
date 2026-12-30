$ErrorActionPreference = 'Stop'
$source = Get-Content -Raw (Join-Path $PSScriptRoot '../../Amugram/Collections/SearchChatsCollection.cs')
foreach ($fragment in @('_internal = filters?.ToList()', 'GetBasicGroup(basic.BasicGroupId)?.CanInviteUsers()',
    'GetSupergroup(super.SupergroupId)?.CanInviteUsers()', 'savedMessages is Chat chat && !IsFiltered(chat)',
    'supergroup.IsChannel ? Icons.Channel : Icons.Group')) {
    if (!$source.Contains($fragment)) { throw "Missing search eligibility safeguard $fragment" }
}
$start = $source.IndexOf('else if (_type == SearchChatsType.BasicAndSupergroups)')
$end = $source.IndexOf('else if (_type == SearchChatsType.PrivateAndGroups)', $start)
if ($start -lt 0 -or $end -lt 0 -or $source.Substring($start, $end - $start) -notmatch 'return true;') {
    throw 'Non-group chats must be excluded from group selection'
}
Write-Output 'Search chat eligibility checks passed'
