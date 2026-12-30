$ErrorActionPreference = 'Stop'

$theme = Get-Content -LiteralPath (Join-Path $PSScriptRoot '../../Amugram/Common/Theme.cs') -Raw
$start = $theme.IndexOf('private void ApplyResolvedPalette(', [StringComparison]::Ordinal)
$end = $theme.IndexOf('private static bool IsApplicationBrush(', $start, [StringComparison]::Ordinal)
if ($start -lt 0 -or $end -lt $start) { throw 'Cannot locate palette application.' }
$apply = $theme.Substring($start, $end - $start)

foreach ($metric in @('dictionaryMs=', 'dictionaryLoaded=', 'ownedMs=', 'externalMs=', 'externalKeys=', 'outgoingMs=')) {
    if (-not $apply.Contains($metric)) { throw "Missing startup theme phase metric $metric" }
}
if ($apply -notmatch 'dictionaryStarted[\s\S]{0,500}MergedDictionaries\.Add[\s\S]{0,300}ownedStarted' -or
    $apply -notmatch 'externalStarted[\s\S]{0,400}UpdateExistingResource[\s\S]{0,400}externalTicks' -or
    $apply -notmatch 'ownedDone[\s\S]{0,1000}outgoingStarted[\s\S]{0,500}UpdateOutgoingResources') {
    throw 'Theme phase timings must surround dictionary loading, external updates and outgoing-resource updates.'
}
if (-not $apply.Contains('ownedDone - ownedStarted - externalTicks')) {
    throw 'Owned resource time must exclude the measured external updates.'
}

# Removing diagnostic blocks models a release compilation. No phase timestamps,
# counters, formatting or helper calls should survive that compilation.
$release = [regex]::Replace($apply, '(?ms)^#if DEBUG \|\| AMUGRAM_DIAGNOSTICS\r?\n.*?^#endif\r?\n?', '')
if ($release -match 'measurePhases|PalettePhaseMilliseconds|GetTimestamp|theme\.palette\.apply\.phases|externalTicks|ownedStarted') {
    throw 'Theme phase diagnostics must be absent from release code.'
}
'PASS: Theme startup phase timings cover dictionary, owned resources, external updates and outgoing resources without release instrumentation.'
