$ErrorActionPreference = 'Stop'
$source = Get-Content -Raw (Join-Path $PSScriptRoot '../../Amugram/Services/NotificationsService.cs')
$attach = $source.IndexOf('_pushChannel.PushNotificationReceived += OnPushNotificationReceived;')
$register = $source.IndexOf('new RegisterDevice(new DeviceTokenWindowsPush')
if ($attach -lt 0 -or $register -lt $attach) { throw 'Foreground handler must precede server registration' }
if ([regex]::Matches($source, [regex]::Escape('_pushChannel.PushNotificationReceived -= OnPushNotificationReceived;')).Count -lt 2) {
    throw 'Replacement and close must detach the old handler'
}
Write-Output 'Push channel handler lifetime checks passed'
