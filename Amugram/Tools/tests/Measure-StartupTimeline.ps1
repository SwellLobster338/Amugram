param(
    [string]$TracePath = 'E:\amugram\Logs\device-395-PortStartup.txt'
)

$ErrorActionPreference = 'Stop'
if (-not (Test-Path -LiteralPath $TracePath)) {
    throw "Startup trace not found: $TracePath. Supply -TracePath with a PortStartup.txt capture."
}

$lines = Get-Content -LiteralPath $TracePath
function Find-StageTime([string]$Name, [switch]$Last, [switch]$Optional) {
    $pattern = '^([^ ]+) stage=' + [regex]::Escape($Name) + '(?:[^\s]*)(?:\s|$)'
    $matches = @($lines | ForEach-Object {
        if ($_ -match $pattern) { [DateTimeOffset]::Parse($Matches[1]).UtcDateTime }
    })
    if ($matches.Count -eq 0) {
        if ($Optional) { return $null }
        throw "Required startup stage not found: $Name"
    }
    if ($Last) { return $matches[-1] }
    return $matches[0]
}
function Find-TraceTime([string]$Name, [switch]$Last, [switch]$Optional) {
    $pattern = '^([^ ]+) trace=' + [regex]::Escape($Name) + '(?:[^\s]*)(?:\s|$)'
    $matches = @($lines | ForEach-Object {
        if ($_ -match $pattern) { [DateTimeOffset]::Parse($Matches[1]).UtcDateTime }
    })
    if ($matches.Count -eq 0) {
        if ($Optional) { return $null }
        throw "Required startup trace not found: $Name"
    }
    if ($Last) { return $matches[-1] }
    return $matches[0]
}

$entry = Find-StageTime 'Process.entry' -Optional
if (-not $entry) { $entry = Find-StageTime 'Diagnostics.begin' }
$visible = Find-StageTime 'Startup.firstFrame' -Optional
$window = Find-StageTime 'Window.initialize' -Optional
$appCreated = Find-StageTime 'Application.App.created' -Optional
$clientBegin = Find-StageTime 'TDLib.client.create.begin:1' -Optional
$clientDone = Find-StageTime 'TDLib.client.create.done:1' -Optional
$authReady = Find-StageTime 'Navigation.auth:AuthorizationStateReady' -Optional
$firstContent = Find-StageTime 'Root.firstContent.ready' -Optional
$firstChatLoad = Find-StageTime 'Chats.load.end:list=0:' -Optional
$mainXamlBegin = Find-StageTime 'Main.xaml.begin' -Optional
$mainXaml = Find-StageTime 'Main.xaml.done' -Optional
$mainLoaded = Find-StageTime 'Main.loaded' -Optional
$firstModel = Find-TraceTime 'Main.chatlist.firstModel.available' -Optional
$firstContainer = Find-TraceTime 'Main.chatlist.firstContainer.phase0' -Optional
$firstRow = Find-TraceTime 'chatlist.firstRow.rendering' -Optional

# Report the observed launch's elapsed work even when instrumentation ends early
# (for example, when a test is interrupted before authorization or first content).
$lastObserved = $null
foreach ($line in $lines) {
    if ($line -match '^([^ ]+) (?:stage|trace)=') {
        $lastObserved = [DateTimeOffset]::Parse($Matches[1]).UtcDateTime
    }
}

$measurements = [System.Collections.Generic.List[object]]::new()
function Add-Measurement([string]$Name, $Start, $End) {
    if ($null -ne $Start -and $null -ne $End) {
        $seconds = ($End - $Start).TotalSeconds
        if ($seconds -ge 0) {
            $measurements.Add([pscustomobject]@{ Segment = $Name; Seconds = $seconds; Note = $null })
        }
        else {
            $measurements.Add([pscustomobject]@{
                Segment = $Name
                Seconds = $null
                Note = 'completed {0:N2}s before the start marker' -f [Math]::Abs($seconds)
            })
        }
    }
}
Add-Measurement 'Process start to first frame' $entry $visible
Add-Measurement 'Process start to Window.initialize' $entry $window
Add-Measurement 'Process start to TDLib create begins' $entry $clientBegin
Add-Measurement 'TDLib Client.Create' $clientBegin $clientDone
Add-Measurement 'TDLib create done to authorization ready' $clientDone $authReady
Add-Measurement 'Authorization ready to Main XAML complete' $authReady $mainXaml
Add-Measurement 'MainPage XAML construction' $mainXamlBegin $mainXaml
Add-Measurement 'First chat model to first container' $firstModel $firstContainer
Add-Measurement 'First container to first rendered chat row' $firstContainer $firstRow
Add-Measurement 'Main XAML to first content' $mainXaml $firstContent
Add-Measurement 'Process start to first content' $entry $firstContent
Add-Measurement 'Process start to first main-list LoadChats result' $entry $firstChatLoad
$measurements | ForEach-Object {
    if ($null -ne $_.Seconds) { '{0,-53} {1,7:N2}s' -f $_.Segment, $_.Seconds }
    else { '{0,-53} {1}' -f $_.Segment, $_.Note }
}
if ($lastObserved) { 'Last startup event observed: {0:N2}s after process entry' -f ($lastObserved - $entry).TotalSeconds }
foreach ($name in @('Startup.firstFrame','Navigation.auth:AuthorizationStateReady','Root.firstContent.ready')) {
    if (-not (Find-StageTime $name -Optional)) { "Missing event: $name" }
}
if (-not $firstContent) { Write-Warning 'Trace does not show first chat content; this is a partial or stalled launch, not a successful startup measurement.' }

if (($clientBegin -and $clientDone -and $clientDone -lt $clientBegin) -or ($visible -and $visible -lt $entry) -or ($mainXaml -and $mainXaml -lt $entry) -or ($firstContent -and $firstContent -lt $entry) -or ($firstChatLoad -and $firstChatLoad -lt $entry)) {
    throw 'Startup timestamps are out of order; check that the trace is from one launch.'
}
