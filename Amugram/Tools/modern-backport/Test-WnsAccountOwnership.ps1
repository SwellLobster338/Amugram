$ErrorActionPreference = 'Stop'
$source = Get-Content -Raw (Join-Path $PSScriptRoot '../../Amugram/Services/NotificationsService.cs')
$foreground = $source.Substring($source.IndexOf('private async void OnPushNotificationReceived'))
$foreground = $foreground.Substring(0, $foreground.IndexOf('private async Task EnsureToastCollectionAsync'))
$owner = $foreground.IndexOf('receiver.Id != _settings.PushReceiverId')
$cancel = $foreground.IndexOf('args.Cancel = true')
$process = $foreground.IndexOf('new ProcessPushNotification(payload)')
if ($owner -lt 0 -or $cancel -le $owner -or $process -le $cancel) {
    throw 'Raw pushes must be cancelled only after account ownership is verified.'
}
$logout = $source.Substring($source.IndexOf('public async Task UnregisterAsync()'))
$logout = $logout.Substring(0, $logout.IndexOf('public async Task CloseAsync()'))
if ($logout -notmatch '_pushChannel\.PushNotificationReceived -= OnPushNotificationReceived;' -or
    $logout -notmatch '_pushChannel = null;') {
    throw 'Unregister must detach the account handler without closing the shared channel.'
}
Write-Output 'WNS account ownership source checks passed.'
