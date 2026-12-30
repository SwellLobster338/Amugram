[CmdletBinding()]
param(
    [Parameter(Mandatory = $true, Position = 0)]
    [ValidateScript({ Test-Path -LiteralPath $_ -PathType Leaf })]
    [string]$TracePath,
    [int]$StoryId = 0
)

$ErrorActionPreference = 'Stop'

$culture = [Globalization.CultureInfo]::InvariantCulture
$styles = [Globalization.DateTimeStyles]::AssumeUniversal -bor [Globalization.DateTimeStyles]::AdjustToUniversal
$text = [IO.File]::ReadAllText((Resolve-Path -LiteralPath $TracePath))

# Device Portal traces may split one long diagnostic over multiple physical
# lines. Start a new record at each timestamp; append non-timestamp lines.
$records = [Collections.Generic.List[string]]::new()
$current = $null
foreach ($line in ($text -replace "`r", '').Split("`n")) {
    if ([string]::IsNullOrWhiteSpace($line)) { continue }
    if ($line -match '^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}(?:\.\d+)?Z\s') {
        if ($null -ne $current) { $records.Add($current) }
        $current = $line.Trim()
    }
    elseif ($null -ne $current) {
        $current += ' ' + $line.Trim()
    }
    else {
        $records.Add($line.Trim())
    }
}
if ($null -ne $current) { $records.Add($current) }

$popupEvents = [Collections.Generic.List[object]]::new()
$playEvents = [Collections.Generic.List[object]]::new()
$frameEvents = [Collections.Generic.List[object]]::new()
$decodeRates = [Collections.Generic.List[double]]::new()
$drawRates = [Collections.Generic.List[double]]::new()
$decoderConfigurations = [Collections.Generic.List[object]]::new()
$failures = [Collections.Generic.List[string]]::new()
$currentDecoderStoryId = $null

foreach ($record in $records) {
    $stampMatch = [regex]::Match($record, '^(?<time>\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}(?:\.\d+)?Z)')
    $timestamp = [DateTime]::MinValue
    if ($stampMatch.Success) {
        [void][DateTime]::TryParse($stampMatch.Groups['time'].Value, $culture, $styles, [ref]$timestamp)
    }

    # Native decoder-open diagnostics do not currently contain a story ID.
    # Associate them with the latest MainPage decoder activation/start marker.
    $eventMatch = [regex]::Match($record, 'stories\.viewer\.decoder\.(?:activate|start)\s+story=(?<story>\d+)')
    if ($eventMatch.Success) {
        $currentDecoderStoryId = [int]$eventMatch.Groups['story'].Value
    }

    if ($record -match 'stories\.viewer\.decoder\s') {
        $threadMatch = [regex]::Match($record, '(?:threads|thread_count)\s*=\s*(?<value>[^,\s]+)')
        $threadTypeMatch = [regex]::Match($record, 'activeThreadType\s*=\s*(?<value>[^,\s]+)')
        $threadCount = $null
        $threadType = $null
        $parsedThreadCount = 0
        $parsedThreadType = 0
        if ($threadMatch.Success -and [int]::TryParse($threadMatch.Groups['value'].Value, [Globalization.NumberStyles]::Integer, $culture, [ref]$parsedThreadCount)) {
            $threadCount = $parsedThreadCount
        }
        if ($threadTypeMatch.Success -and [int]::TryParse($threadTypeMatch.Groups['value'].Value, [Globalization.NumberStyles]::Integer, $culture, [ref]$parsedThreadType)) {
            $threadType = $parsedThreadType
        }

        if ($null -eq $StoryId -or $StoryId -eq 0 -or $currentDecoderStoryId -eq $StoryId) {
            $decoderConfigurations.Add([pscustomobject]@{
                StoryId = $currentDecoderStoryId
                TimestampUtc = $timestamp
                ThreadCount = $threadCount
                ActiveThreadType = $threadType
            })
        }
    }

    $eventMatch = [regex]::Match($record, 'stories\.viewer\.popup\.open\s+story=(?<story>\d+)\s+elapsedMs=(?<ms>\d+)')
    if ($eventMatch.Success -and ($StoryId -eq 0 -or [int]$eventMatch.Groups['story'].Value -eq $StoryId)) {
        $popupEvents.Add([pscustomobject]@{ StoryId = [int]$eventMatch.Groups['story'].Value; TimestampUtc = $timestamp; ElapsedMs = [long]$eventMatch.Groups['ms'].Value })
    }

    $eventMatch = [regex]::Match($record, 'stories\.viewer\.video\.play\s+requested\s+story=(?<story>\d+)')
    if ($eventMatch.Success -and ($StoryId -eq 0 -or [int]$eventMatch.Groups['story'].Value -eq $StoryId)) {
        $playEvents.Add([pscustomobject]@{ StoryId = [int]$eventMatch.Groups['story'].Value; TimestampUtc = $timestamp })
    }

    $eventMatch = [regex]::Match($record, 'stories\.viewer\.decoder\.first-frame\s+story=(?<story>\d+)')
    if ($eventMatch.Success -and ($StoryId -eq 0 -or [int]$eventMatch.Groups['story'].Value -eq $StoryId)) {
        $frameEvents.Add([pscustomobject]@{ StoryId = [int]$eventMatch.Groups['story'].Value; TimestampUtc = $timestamp })
    }

    $eventMatch = [regex]::Match($record, 'decodeFps\s*=\s*(?<decode>[0-9]+(?:\.[0-9]+)?)\s*,\s*canvasDrawFps\s*=\s*(?<draw>[0-9]+(?:\.[0-9]+)?)')
    if ($eventMatch.Success) {
        $decode = 0.0
        $draw = 0.0
        if ([double]::TryParse($eventMatch.Groups['decode'].Value, [Globalization.NumberStyles]::Float, $culture, [ref]$decode) -and
            [double]::TryParse($eventMatch.Groups['draw'].Value, [Globalization.NumberStyles]::Float, $culture, [ref]$draw)) {
            $decodeRates.Add($decode)
            $drawRates.Add($draw)
        }
    }

    if ($record -match 'UnhandledException|trace=failure|0x802B000A') {
        $failures.Add($record)
    }
}

$frameLatencies = [Collections.Generic.List[long]]::new()
foreach ($frame in $frameEvents) {
    $play = $playEvents | Where-Object { $_.StoryId -eq $frame.StoryId -and $_.TimestampUtc -le $frame.TimestampUtc } | Sort-Object TimestampUtc -Descending | Select-Object -First 1
    if ($play -and $frame.TimestampUtc -ne [DateTime]::MinValue -and $play.TimestampUtc -ne [DateTime]::MinValue) {
        $frameLatencies.Add([long]($frame.TimestampUtc - $play.TimestampUtc).TotalMilliseconds)
    }
}

function Get-RateStats([Collections.Generic.List[double]]$values) {
    if ($values.Count -eq 0) {
        return [pscustomobject]@{ Count = 0; Average = $null; Minimum = $null; Maximum = $null }
    }
    $measure = $values | Measure-Object -Average -Minimum -Maximum
    return [pscustomobject]@{
        Count = $values.Count
        Average = [Math]::Round([double]$measure.Average, 2)
        Minimum = [double]$measure.Minimum
        Maximum = [double]$measure.Maximum
    }
}

$latestDecoderConfiguration = $null
if ($decoderConfigurations.Count -gt 0) {
    $latestDecoderConfiguration = $decoderConfigurations[$decoderConfigurations.Count - 1]
}

[pscustomobject]@{
    TracePath = (Resolve-Path -LiteralPath $TracePath).Path
    StoryIdFilter = if ($StoryId -eq 0) { $null } else { $StoryId }
    RateScope = 'Whole trace; FPS records do not carry a story ID.'
    PopupEvents = @($popupEvents.ToArray())
    FirstFrameLatenciesMs = @($frameLatencies.ToArray())
    DecoderFps = Get-RateStats $decodeRates
    CanvasDrawFps = Get-RateStats $drawRates
    DecoderConfiguration = $latestDecoderConfiguration
    FailureCount = $failures.Count
    FailureMarkers = @($failures.ToArray())
}
