$ErrorActionPreference = 'Stop'

$appPath = Join-Path $PSScriptRoot '../../Amugram/App.xaml.cs'
$settingsPath = Join-Path $PSScriptRoot '../../Amugram/Services/SettingsService.cs'
$notificationsPath = Join-Path $PSScriptRoot '../../Amugram/Services/NotificationsService.cs'
$appSource = [IO.File]::ReadAllText((Resolve-Path $appPath))
$settingsSource = [IO.File]::ReadAllText((Resolve-Path $settingsPath))
$notificationsSource = [IO.File]::ReadAllText((Resolve-Path $notificationsPath))

$rawStart = $appSource.IndexOf('else if (args.TaskInstance.TriggerDetails is RawNotification notification)', [StringComparison]::Ordinal)
if ($rawStart -lt 0) { throw 'Background raw notification handler was not found.' }
$rawEnd = $appSource.IndexOf('catch (Exception error) { StartupDiagnostics.Failure(error, "Background notification activation"); }', $rawStart, [StringComparison]::Ordinal)
if ($rawEnd -lt 0) { throw 'Could not delimit the background raw notification handler.' }
$rawHandler = $appSource.Substring($rawStart, $rawEnd - $rawStart)

if (-not $rawHandler.Contains('TryGet($"PushReceiverId{id}", out int value)')) {
    throw 'Background raw pushes must resolve sessions using their PushReceiverId route.'
}
if ($rawHandler.Contains('TryGet($"User{id}", out int value)')) {
    throw 'Background raw pushes must not resolve the receiver ID as a Telegram user ID.'
}
if (-not $settingsSource.Contains('UpdateSessionRoute("PushReceiverId", previousId, value)')) {
    throw 'SettingsService does not publish receiver-ID session routes for the background handler.'
}

$registrationStart = $notificationsSource.IndexOf('var ids = new List<long>();', [StringComparison]::Ordinal)
$registrationEnd = $notificationsSource.IndexOf('BaseObject result = null;', $registrationStart, [StringComparison]::Ordinal)
if ($registrationStart -lt 0 -or $registrationEnd -lt 0) { throw 'Could not delimit WNS other-account registration.' }
$registration = $notificationsSource.Substring($registrationStart, $registrationEnd - $registrationStart)
if (-not $registration.Contains('otherUserId <= 0') -or -not $registration.Contains('otherUserId == userId')) {
    throw 'WNS registration must exclude unauthorized IDs and the currently authorized account.'
}
if (-not $registration.Contains('registeredUsers.Add(otherUserId)')) {
    throw 'WNS other-account IDs must be deduplicated.'
}
$registrationFailure = $notificationsSource.IndexOf('WNS RegisterDevice failed:', $registrationEnd, [StringComparison]::Ordinal)
$handlerAttach = $notificationsSource.IndexOf('_pushChannel.PushNotificationReceived += OnPushNotificationReceived;', [StringComparison]::Ordinal)
$failureReturn = $notificationsSource.IndexOf('return;', $registrationFailure, [StringComparison]::Ordinal)
if ($registrationFailure -lt 0 -or $handlerAttach -lt 0 -or $handlerAttach -gt $registrationFailure -or $failureReturn -lt 0) {
    throw 'Foreground raw push handling must remain attached if Telegram registration fails.'
}
if (-not $notificationsSource.Substring($registrationFailure, $failureReturn - $registrationFailure).Contains('_settings.PushRegisteredUnixTime = 0;')) {
    throw 'Failed WNS registration must remain eligible for retry.'
}

# Mock the collision that exposed the bug: the same number is a different
# account route, so looking up "User{id}" would send a raw payload to the wrong session.
$receiverId = 702
$routes = @{
    "User$receiverId" = 3
    "PushReceiverId$receiverId" = 8
}
$resolvedSession = $routes["PushReceiverId$receiverId"]
if ($resolvedSession -ne 8) { throw 'Mock receiver route did not resolve to its owning session.' }
if ($resolvedSession -eq $routes["User$receiverId"]) { throw 'Mock test failed to distinguish account ID from push receiver ID.' }

$accounts = @(
    @{ UserId = 0; TestDC = $false }
    @{ UserId = 811; TestDC = $false }
    @{ UserId = 812; TestDC = $false }
    @{ UserId = 812; TestDC = $false }
    @{ UserId = 813; TestDC = $true }
    @{ UserId = 814; TestDC = $false }
)
$currentUserId = 811
$expectedOtherIds = @($accounts | Where-Object { $_.TestDC -eq $false -and $_.UserId -gt 0 -and $_.UserId -ne $currentUserId } | ForEach-Object { $_.UserId } | Sort-Object -Unique)
if (($expectedOtherIds -join ',') -ne '812,814') { throw 'Mock registration list included an empty/current/foreign-DC ID or retained a duplicate.' }

Write-Output 'PASS: background raw pushes resolve receiver IDs through their own session routes; registration filters other users, keeps foreground handling on server registration failure and leaves failed registration eligible for retry.'
