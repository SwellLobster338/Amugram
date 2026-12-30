$ErrorActionPreference = 'Stop'
$source = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Services/NotificationsService.cs') -Raw
$start = $source.IndexOf('public async Task SynchronizeNotificationsAsync(')
$end = $source.IndexOf('public void Handle(UpdateHavePendingNotifications', $start)
$body = $source.Substring($start, $end - $start)
if ([regex]::Matches($body, 'if \(!ReferenceEquals\(update, _notificationSnapshot\)\) return;').Count -lt 2) { throw 'Stale snapshot guards missing' }
if ($body -notmatch 'finally \{ _snapshotGate.Release\(\); \}') { throw 'Snapshot gate release missing' }
if ($source -notmatch 'volatile UpdateActiveNotifications _notificationSnapshot') { throw 'Snapshot visibility missing' }
'Notification snapshot contract passed'