$ErrorActionPreference = 'Stop'
$source = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Services/NotificationsService.cs') -Raw
$start = $source.IndexOf('private async Task RegisterCoreAsync(bool refresh)')
$end = $source.IndexOf('private static void RestoreSessionRoutes', $start)
$body = $source.Substring($start, $end - $start)
foreach ($token in @('_pushChannel.ExpirationTime > DateTimeOffset.UtcNow.AddMinutes(5)', '!registrationExpired', '_settings.PushReceiverId != 0', '!string.IsNullOrEmpty(_settings.PushToken)', 'now - lastRegistration >= 24 * 60 * 60')) { if (-not $body.Contains($token)) { throw "Missing $token" } }
if ($body.IndexOf('var registrationExpired') -gt $body.IndexOf('if (_alreadyRegistered')) { throw 'Expiry checked too late' }
'WNS registration refresh contract passed'
foreach ($token in @('SchedulePushRefresh(', 'TimeSpan.FromHours(1)', 'Timeout.InfiniteTimeSpan', 'if (refresh && !_pushRefreshEnabled) return;', '_pushRefreshTimer?.Dispose()', 'StopPushRefresh();', 'channel.ExpirationTime <= DateTimeOffset.UtcNow.AddMinutes(5)')) {
    if (-not $source.Contains($token)) { throw "Missing lifecycle guard $token" }
}
'WNS refresh lifecycle contract passed'