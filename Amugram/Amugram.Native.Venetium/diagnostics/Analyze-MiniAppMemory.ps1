[CmdletBinding()]
param(
    [Parameter(Mandatory=$true, Position=0)]
    [string] $Path,
    [ValidateRange(1, 1000)]
    [int] $Tail = 80
)

# Parse the opt-in native Mini App telemetry into individual records. This is
# intentionally descriptive: VirtualQuery categories and allocator counters
# overlap and are sampled at different times, so this tool never sums them.
$ErrorActionPreference = 'Stop'
$resolved = (Resolve-Path -LiteralPath $Path).Path
$lines = Get-Content -LiteralPath $resolved
$recordNames = @(
    'native_create', 'native_close', 'close_memory', 'close_trim_requested',
    'app_commit', 'system_memory', 'process_regions', 'allocation_types',
    'allocation_groups', 'post_close_memory', 'allocator_memory',
    'engine_cpp_memory', 'engine_v8_memory', 'engine_native_memory',
    'engine_sw_image_memory'
)
$records = [System.Collections.Generic.List[object]]::new()
$lineNumber = 0
foreach ($line in $lines) {
    $lineNumber++
    if ($line -notmatch '^(?<kind>\S+)(?:\s+(?<payload>.*))?$') { continue }
    $kind = $Matches.kind
    if ($recordNames -notcontains $kind) { continue }
    $fields = [ordered]@{}
    $payload = $Matches.payload
    if ($payload) {
        foreach ($match in [regex]::Matches($payload, '(?<name>[A-Za-z0-9_]+)=(?<value>[^\s]+)')) {
            $name = $match.Groups['name'].Value
            $value = $match.Groups['value'].Value
            [UInt64] $number = 0
            if ([UInt64]::TryParse($value, [ref]$number)) { $fields[$name] = $number }
            else { $fields[$name] = $value }
        }
    }
    $records.Add([pscustomobject]@{
        Line = $lineNumber
        Kind = $kind
        Fields = $fields
        Raw = $line
    })
}
if ($records.Count -eq 0) {
    throw "No supported Mini App memory records were found in $resolved."
}

Write-Output "Parsed $($records.Count) records from $resolved"
Write-Output 'Recent records (arrays remain intact and are not added together)'
$records | Select-Object -Last $Tail | ForEach-Object { Write-Output $_.Raw }

Write-Output ''
Write-Output 'Scalar observations by record type and field'
$observations = foreach ($record in $records) {
    foreach ($entry in $record.Fields.GetEnumerator()) {
        if ($entry.Key -eq 'sample' -or $entry.Value -isnot [UInt64]) { continue }
        [pscustomobject]@{
            Kind = $record.Kind
            Field = $entry.Key
            Value = [double]$entry.Value
            Line = $record.Line
        }
    }
}
$observations | Group-Object Kind,Field | ForEach-Object {
    $items = @($_.Group | Sort-Object Line)
    $first = $items[0]
    $last = $items[-1]
    $minimum = ($items | Measure-Object Value -Minimum).Minimum
    $maximum = ($items | Measure-Object Value -Maximum).Maximum
    [pscustomobject]@{
        Record = $first.Kind
        Field = $first.Field
        Count = $items.Count
        First = $first.Value
        Last = $last.Value
        Min = $minimum
        Max = $maximum
    }
} | Format-Table -AutoSize | Out-String -Width 180 | Write-Output

Write-Output 'Interpretation limits'
Write-Output 'Each telemetry record is a point observation. Sample indices can restart in different samplers.'
Write-Output 'Private, mapped, and image values are VirtualQuery categories, not component identities.'
Write-Output 'PA/V8/Chromium counters can overlap and may be sampled asynchronously. Do not sum them.'
Write-Output 'Working Set measures resident pages and does not explain retained Commit Size.'
