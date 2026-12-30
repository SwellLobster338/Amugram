$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '..\..\Amugram'
$app = [IO.File]::ReadAllText((Join-Path $root 'App.xaml.cs'))
$resolve = $app.IndexOf('TLContainer.Current.Resolve<IVoIPService>(session.Value)')
$process = $app.IndexOf('new ProcessPushNotification(notification.Content)')
$drain = $app.IndexOf('concrete.DrainNotificationWorkAsync()')
if ($resolve -lt 0 -or $process -le $resolve -or $drain -le $process) { throw 'Background call routing order invalid' }
if ($app.Contains('pushError.Code + ":" + pushError.Message')) { throw 'Push error text may expose payload' }
Write-Output 'PASS: background routing and diagnostic source contracts'

$notifications = [IO.File]::ReadAllText((Join-Path $root 'Services\NotificationsService.cs'))
$start = $notifications.IndexOf('public Task CloseAsync()')
$end = $notifications.IndexOf('private readonly TaskCompletionSource<AuthorizationState>', $start)
if ($start -lt 0 -or $end -lt 0) { throw 'CloseAsync missing' }
$close = $notifications.Substring($start, $end - $start)
if ($close.Contains('channel.Close()') -or !$close.Contains('PushNotificationReceived -= OnPushNotificationReceived')) {
    throw 'Account sign-in must detach its handler without closing the shared WNS channel'
}
Write-Output 'PASS: shared WNS channel remains open during account sign-in'
