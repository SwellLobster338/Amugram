param(
    [Parameter(Mandatory = $true)]
    [string]$Path
)

$ErrorActionPreference = 'Stop'
if (-not (Test-Path -LiteralPath $Path -PathType Leaf)) {
    throw "Trace file not found: $Path"
}

$events = New-Object System.Collections.Generic.List[object]
$sequence = 0
$pattern = '^(?<time>\S+) trace=miniapp\.(?<stage>(?:navigation\.(?:begin|complete)|navigation_completed\.(?:failed|success))|navigation_starting\.[a-z_]+|navigation\.retry|content_loading|content_loaded|long_running_script|dom_content_loaded|document\.state\.(?:ready|invalid)|bridge\.event type=[A-Za-z0-9_]+)(?: status=(?<status>[A-Za-z0-9_]+))?(?: elapsed_ms=(?<elapsed>[0-9]+))?(?: checks=(?<checks>[0-9]+))?'
foreach ($line in Get-Content -LiteralPath $Path) {
    if ($line -match $pattern) {
        $timestampText = $Matches.time
        $stageText = $Matches.stage
        $timestamp = [DateTimeOffset]::Parse($timestampText, [Globalization.CultureInfo]::InvariantCulture)
        $detail = @()
        if ($Matches.status) { $detail += "status=$($Matches.status)" }
        if ($Matches.elapsed) { $detail += "elapsed_ms=$($Matches.elapsed)" }
        if ($Matches.checks) { $detail += "checks=$($Matches.checks)" }
        foreach ($field in @('body_children', 'scripts', 'module_scripts', 'styles', 'resources')) {
            if ($line -match ('(?:^|\s)' + [regex]::Escape($field) + '=(?<value>[0-9]{1,6})(?:\s|$)')) {
                $detail += "$field=$($Matches.value)"
            }
        }
        if ($line -match '(?:^|\s)root_present=(?<value>true|false)(?:\s|$)') {
            $detail += "root_present=$($Matches.value)"
        }
        $events.Add([pscustomobject]@{
            Timestamp = $timestamp
            Sequence = $sequence
            Text = $timestampText + ' trace=miniapp.' + $stageText + $(if ($detail.Count) { ' ' + ($detail -join ' ') } else { '' })
        })
        $sequence++
    }
}

if ($events.Count -eq 0) {
    Write-Output 'No safe Mini App navigation/content/DOM/bridge records found.'
    exit 0
}

# Startup traces may be appended by concurrent callbacks. Sort by their own UTC timestamps.
foreach ($event in ($events | Sort-Object Timestamp, Sequence)) {
    Write-Output $event.Text
}

$lines = Get-Content -LiteralPath $Path
$checks = [ordered]@{
    'navigation failed observed' = [bool]($lines | Where-Object { $_ -match 'trace=miniapp\.navigation_completed\.failed status=[A-Za-z0-9_]+' })
    'navigation success observed' = [bool]($lines | Where-Object { $_ -match 'trace=miniapp\.navigation_completed\.success' })
    'ContentLoading observed' = [bool]($lines | Where-Object { $_ -match 'trace=miniapp\.content_loading' })
    'LongRunningScriptDetected observed' = [bool]($lines | Where-Object { $_ -match 'trace=miniapp\.long_running_script elapsed_ms=[0-9]+' })
    'DOMContentLoaded observed' = [bool]($lines | Where-Object { $_ -match 'trace=miniapp\.dom_content_loaded' })
    'DOM diagnostic observed' = [bool]($lines | Where-Object { $_ -match 'trace=miniapp\.document\.state\.(ready|invalid)' })
    'bridge event observed' = [bool]($lines | Where-Object { $_ -match 'trace=miniapp\.bridge\.event type=[A-Za-z0-9_]+' })
}
Write-Output ''
foreach ($key in $checks.Keys) {
    Write-Output ("{0}: {1}" -f $key, $(if ($checks[$key]) { 'yes' } else { 'no' }))
}
