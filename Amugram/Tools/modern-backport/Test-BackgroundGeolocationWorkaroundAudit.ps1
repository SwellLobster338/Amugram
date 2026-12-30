$ErrorActionPreference = 'Stop'
$repoRoot = (Resolve-Path "$PSScriptRoot\..\..\..").Path
$appRoot = Join-Path $repoRoot 'Amugram\Amugram'
$locationPath = Join-Path $appRoot 'Services\LocationService.cs'
$toastPath = Join-Path $appRoot 'Common\Toast.cs'
$manifestPath = Join-Path $appRoot 'Package.appxmanifest'
$sendLocationPath = Join-Path $appRoot 'ViewModels\SendLocationViewModel.cs'
$messagesPath = Join-Path $appRoot 'ViewModels\DialogViewModel.Messages.cs'

foreach ($path in @($locationPath, $toastPath, $manifestPath, $sendLocationPath, $messagesPath)) {
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) { throw "Required audit source is missing: $path" }
}

$location = [IO.File]::ReadAllText($locationPath)
$toast = [IO.File]::ReadAllText($toastPath)
$sendLocation = [IO.File]::ReadAllText($sendLocationPath)
$messages = [IO.File]::ReadAllText($messagesPath)
[xml]$manifest = [IO.File]::ReadAllText($manifestPath)

if ($location -match 'ExtendedExecutionSession|ExtendedExecutionReason\.LocationTracking|LocationTrigger|StartTrackingAsync|StopTracking\s*\(') {
    throw 'The unused geolocation-backed background/extended-execution path remains in LocationService.'
}
if ($location -notmatch 'Task<Location>\s+GetPositionAsync\s*\(' -or
    $location -notmatch 'GetGeopositionAsync\s*\(') {
    throw 'One-shot location lookup used by explicit send-location flows was removed.'
}
if ($sendLocation -notmatch '_locationService\.GetPositionAsync\s*\(' -or
    $messages -notmatch '_locationService\.GetPositionAsync\s*\(') {
    throw 'An explicit share-location path no longer obtains a one-shot position.'
}

$productionCs = Get-ChildItem -LiteralPath $appRoot -Recurse -File -Filter '*.cs' |
    Where-Object { $_.FullName -notmatch '[\\/]obj(?:AmugramE?)?[\\/]' }
foreach ($file in $productionCs) {
    $source = [IO.File]::ReadAllText($file.FullName)
    if ($source -match 'ExtendedExecutionReason\.LocationTracking|\bLocationTrigger\b|\bStartTrackingAsync\s*\(') {
        throw "Geolocation keepalive or unused tracking reference found in $($file.FullName)."
    }
}

$backgroundExtension = @($manifest.Package.Applications.Application.Extensions.Extension |
    Where-Object { $_.Category -eq 'windows.backgroundTasks' })
if ($backgroundExtension.Count -lt 1 -or
    -not (@($backgroundExtension | ForEach-Object { $_.BackgroundTasks.Task.Type }) -contains 'pushNotification')) {
    throw 'The manifest push-notification background entry point is missing.'
}
if ($toast -notmatch 'Register\("InProcessNotificationTask",\s*null,\s*\(\)\s*=>\s*new PushNotificationTrigger\(\)\)' -or
    $toast -notmatch 'Register\("NewInteractiveTask",\s*null,\s*\(\)\s*=>\s*new ToastNotificationActionTrigger\(\)\)') {
    throw 'Legitimate push and toast-action background registrations changed unexpectedly.'
}
$locationCapability = @($manifest.Package.Capabilities.DeviceCapability | Where-Object { $_.Name -eq 'location' })
if ($locationCapability.Count -ne 1) { throw 'The location capability required for explicit location sharing is missing or duplicated.' }

Write-Output 'PASS: no geolocation tracking/extended-execution keepalive remains; push and toast-action background tasks remain registered; explicit one-shot location sharing and its capability remain intact.'
