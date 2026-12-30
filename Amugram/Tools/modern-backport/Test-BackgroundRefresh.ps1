$ErrorActionPreference = 'Stop'
$appRoot = Join-Path $PSScriptRoot '../../Amugram'
$app = [IO.File]::ReadAllText((Join-Path $appRoot 'App.xaml.cs'))
$toast = [IO.File]::ReadAllText((Join-Path $appRoot 'Common/Toast.cs'))
$settings = [IO.File]::ReadAllText((Join-Path $appRoot 'Services/Settings/NotificationsSettings.cs'))
$viewModel = [IO.File]::ReadAllText((Join-Path $appRoot 'ViewModels/Settings/SettingsNotificationsViewModel.cs'))
$page = [IO.File]::ReadAllText((Join-Path $appRoot 'Views/Settings/SettingsNotificationsPage.xaml'))
$manifest = [IO.File]::ReadAllText((Join-Path $appRoot 'Package.appxmanifest'))

foreach ($obsolete in @('RefreshBackgroundNotificationsAsync', '_notificationRefreshRunning', '_lastNotificationRefresh', 'AmugramSyncTimer', 'AmugramSyncNetwork', 'AmugramSyncUser')) {
    if ($app.Contains($obsolete) -or $toast.Contains($obsolete)) { throw "Retired background polling path remains: $obsolete" }
}
if ($app -notmatch 'TriggerDetails is RawNotification notification' -or $app -notmatch 'new ProcessPushNotification\(notification.Content\)') { throw 'Raw WNS payload no longer reaches TDLib processing.' }
if ($app -notmatch 'DrainNotificationWorkAsync\(\)' -or $app -notmatch 'AwaitBackgroundAsync\(concrete.DrainNotificationWorkAsync') { throw 'Raw push activation no longer awaits notification delivery work.' }
if ($app -notmatch 'ToastNotificationActionTriggerDetail' -or $app -notmatch 'service.ProcessAsync\(data\)') { throw 'Interactive toast-action handling was removed.' }
if ($toast -notmatch 'PushNotificationTrigger\(' -or $toast -notmatch 'ToastNotificationActionTrigger\(') { throw 'Push or toast-action triggers are not registered.' }
if ($toast -notmatch 'StartsWith\("AmugramSync"' -or $toast -notmatch 'Unregister\(false\)') { throw 'App upgrade does not unregister old periodic/network/user sync tasks.' }
if ($manifest -notmatch '<Task Type="pushNotification"\s*/>') { throw 'The packaged push background task extension was removed.' }
if ($settings -notmatch 'container\.Values\.Remove\("KeepConnectionAliveInBackground"\)') { throw 'Upgrade does not discard the retired keepalive preference.' }
if ($viewModel.Contains('KeepConnectionAliveInBackground') -or $page.Contains('KeepConnectionAliveInBackground')) { throw 'The retired keepalive toggle remains exposed in settings.' }

'PASS: scheduled/network/user-present polling is gone; WNS raw-push and interactive toast actions remain; legacy polling tasks are unregistered on upgrade.'
