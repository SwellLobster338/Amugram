#requires -Version 7.2
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '../../Amugram')).Path
$manifest = [xml](Get-Content -Raw (Join-Path $root 'Package.appxmanifest'))
$toast = Get-Content -Raw (Join-Path $root 'Common/Toast.cs')
$app = Get-Content -Raw (Join-Path $root 'App.xaml.cs')
$pushDeclarations = @($manifest.SelectNodes('//*[local-name()="Extension"][@Category="windows.backgroundTasks"]') |
    Where-Object { $_.SelectSingleNode('./*[local-name()="BackgroundTasks"]/*[local-name()="Task"][@Type="pushNotification"]') })
if ($pushDeclarations.Count -ne 0) { throw 'Unexpected out-of-process push declaration.' }
if ($toast -notmatch 'Register\("InProcessNotificationTask",\s*null,\s*\(\)\s*=>\s*new PushNotificationTrigger\(\)\)' -or
    $toast -notmatch 'if\s*\(entryPoint\s*!=\s*null\)' -or
    $app -notmatch 'override async void OnBackgroundActivated' -or
    $app -notmatch 'TriggerDetails is RawNotification' -or
    $app -notmatch 'ProcessPushNotification\(notification\.Content\)') {
    throw 'In-process WNS registration or raw notification routing missing.'
}
Write-Output 'PASS: in-process push registration and raw routing source contracts. Delivery requires device verification.'
