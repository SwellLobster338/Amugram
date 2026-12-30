$ErrorActionPreference = 'Stop'
$app = Join-Path $PSScriptRoot '../../Amugram'
$location = [IO.File]::ReadAllText((Join-Path $app 'Services/LocationService.cs'))
$appCode = [IO.File]::ReadAllText((Join-Path $app 'App.xaml.cs'))
$manifest = [IO.File]::ReadAllText((Join-Path $app 'Package.appxmanifest'))
$toast = [IO.File]::ReadAllText((Join-Path $app 'Common/Toast.cs'))

foreach ($obsolete in @('StartNotificationTrackingAsync', 'StopNotificationTracking', '_notificationTracking', '_notificationHeartbeat', 'NotificationHeartbeat', 'GetActiveSessions')) {
    if ($location.Contains($obsolete)) { throw "Notification-only location keepalive remains in LocationService: $obsolete" }
    if ($appCode.Contains($obsolete)) { throw "App lifecycle still calls notification location keepalive: $obsolete" }
}
if ($location -match 'StartTrackingAsync\(|StopTracking\s*\(|ExtendedExecutionSession|ExtendedExecutionReason\.LocationTracking|LocationTrigger') { throw 'Unused geolocation keepalive/tracking was reintroduced.' }
if ($location -notmatch 'GetPositionAsync\(') { throw 'Explicit one-shot location sharing lost its service entry point.' }
if ($location -match 'notifications\.location\.(?:access|request|error|revoked)') { throw 'Location tracking still reports notification-specific activity.' }
if ($manifest -notmatch '<DeviceCapability Name="location"\s*/>') { throw 'Location capability was removed, breaking explicit location features.' }
if ($manifest -notmatch '<Task Type="pushNotification"\s*/>') { throw 'WNS push background task was removed.' }
if ($toast -notmatch 'PushNotificationTrigger\(' -or $toast -notmatch 'ToastNotificationActionTrigger\(') { throw 'Push/toast-action background registrations were removed.' }

'PASS: fake notification GPS keepalive is absent; explicit one-shot location and WNS push/toast background registrations remain.'
