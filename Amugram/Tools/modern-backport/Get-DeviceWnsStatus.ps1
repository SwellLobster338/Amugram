# Read-only WNS evidence summary. Does not launch the app, send pushes or save raw traces.
[CmdletBinding()]
param(
    [string]$PackageFullName,
    [string]$TraceFile
)
$ErrorActionPreference = 'Stop'
$base = 'http://127.0.0.1:10080'
$trace = $null
if ($TraceFile) {
    $trace = [IO.File]::ReadAllText((Resolve-Path -LiteralPath $TraceFile).Path)
} else {
    try {
        $packages = (Invoke-RestMethod "$base/api/app/packagemanager/packages" -TimeoutSec 15).InstalledPackages
    } catch { throw 'Device Portal package list unavailable.' }
    if ($PackageFullName) {
        $matches = @($packages | Where-Object { $_.PackageFullName -eq $PackageFullName })
    } else {
        $matches = @($packages | Where-Object { $_.Name -match '(^|\.)Amugram$' })
    }
    if ($matches.Count -ne 1) { throw 'Select exactly one installed package with -PackageFullName.' }
    $PackageFullName = $matches[0].PackageFullName
    $encoded = [Uri]::EscapeDataString($PackageFullName)
    $uri = "$base/api/filesystem/apps/file?knownfolderid=LocalAppData&filename=PortStartup.txt&packagefullname=$encoded&path=%5CLocalState"
    try {
        $response = Invoke-WebRequest -Uri $uri -TimeoutSec 30 -UseBasicParsing
        $trace = [string]$response.Content
    } catch { throw 'Device Portal startup trace unavailable.' }
}

# Only return allowlisted facts. Never emit trace lines, receiver IDs, URIs,
# account IDs, error messages or payloads.
$events = [ordered]@{
    RegistrationStarted = 'push\.deviceRegistration\.begin'
    ChannelHandlerAttached = 'push\.channel\.handlerAttached'
    RegistrationSucceeded = 'push\.deviceRegistration\.success'
    RegistrationSkippedUnchanged = 'push\.deviceRegistration\.skipped=unchangedRecentChannel'
    RegistrationSkippedUnauthorized = 'push\.deviceRegistration\.skipped=unauthorized'
    RegistrationException = 'push\.deviceRegistration\.exception='
    ForegroundReceived = 'push\.foreground\.received'
    BackgroundReceived = 'push\.background\.raw\.received'
    BackgroundReceiverMissing = 'push\.background\.raw\.receiver=missing'
    BackgroundSessionMissing = 'push\.background\.raw\.session=missing'
    BackgroundProcessed = 'push\.background\.raw\.process='
    BackgroundComplete = 'push\.background\.activation\.complete'
}
$result = [ordered]@{ PackageFullName = $PackageFullName; TraceAvailable = -not [string]::IsNullOrEmpty($trace) }
foreach ($entry in $events.GetEnumerator()) {
    $result[$entry.Key] = [regex]::Matches($trace, $entry.Value).Count
}
$decisions = [regex]::Matches($trace, 'push\.deviceRegistration\.decision channelChanged=(True|False) missingReceiver=(True|False) expired=(True|False)')
if ($decisions.Count -gt 0) {
    $last = $decisions[$decisions.Count - 1]
    $result.LastDecisionChannelChanged = [bool]::Parse($last.Groups[1].Value)
    $result.LastDecisionMissingReceiver = [bool]::Parse($last.Groups[2].Value)
    $result.LastDecisionExpired = [bool]::Parse($last.Groups[3].Value)
}
$result.EvidenceLimit = 'Trace markers only. Channel expiry, Azure/Store configuration and actual delivery are not independently verified.'
[pscustomobject]$result