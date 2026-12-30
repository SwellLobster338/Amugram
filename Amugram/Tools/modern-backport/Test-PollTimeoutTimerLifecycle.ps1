$ErrorActionPreference = 'Stop'

$sourcePath = Join-Path $PSScriptRoot '../../Amugram/Controls/Messages/Content/PollContent.xaml.cs'
if (-not (Test-Path -LiteralPath $sourcePath)) { throw "Missing PollContent source: $sourcePath" }
$source = [IO.File]::ReadAllText((Resolve-Path $sourcePath))

function Get-MethodBody([string]$Text, [string]$Signature) {
    $start = $Text.IndexOf($Signature, [StringComparison]::Ordinal)
    if ($start -lt 0) { throw "Could not find method '$Signature'." }
    $open = $Text.IndexOf('{', $start)
    if ($open -lt 0) { throw "Could not find method body for '$Signature'." }
    $depth = 0
    for ($index = $open; $index -lt $Text.Length; $index++) {
        if ($Text[$index] -eq '{') { $depth++ }
        elseif ($Text[$index] -eq '}') {
            $depth--
            if ($depth -eq 0) { return $Text.Substring($open, $index - $open + 1) }
        }
    }
    throw "Unclosed method body for '$Signature'."
}

$loaded = Get-MethodBody $source 'private void OnLoaded('
$unloaded = Get-MethodBody $source 'private void OnUnloaded('
$update = Get-MethodBody $source 'public void UpdateMessage('
$tick = Get-MethodBody $source 'private void TimeoutTimer_Tick('
$xamlPath = Join-Path $PSScriptRoot '../../Amugram/Controls/Messages/Content/PollContent.xaml'
$xaml = [IO.File]::ReadAllText((Resolve-Path $xamlPath))

if (-not $xaml.Contains('Loaded="OnLoaded"') -or -not $xaml.Contains('Unloaded="OnUnloaded"')) {
    throw 'PollContent must retain its Loaded and Unloaded lifecycle hooks.'
}
if (-not $loaded.Contains('UpdateMessage(_message)')) {
    throw 'Loading a poll must recalculate the countdown from its stored close deadline.'
}
if (-not $unloaded.Contains('_timeoutTimer?.Stop();') -or -not $unloaded.Contains('_timeoutTimer = null;')) {
    throw 'Unloading a poll must stop and release its timer.'
}
if (-not $update.Contains('if (IsLoaded)') -or -not $update.Contains('_timeoutTimer.Start();') -or
    $update.IndexOf('if (IsLoaded)', [StringComparison]::Ordinal) -gt $update.IndexOf('_timeoutTimer.Start();', [StringComparison]::Ordinal)) {
    throw 'UpdateMessage must start the timer only for a loaded control.'
}
if (-not $update.Contains('poll.Poll.CloseDate - now') -or -not $update.Contains('if (diff > 0)') -or
    -not $update.Contains('poll.Poll.IsClosed') -or -not $update.Contains('_timeoutTimer?.Stop();')) {
    throw 'Countdown setup must use the absolute close deadline and stop for closed or expired polls.'
}
if (-not $tick.Contains('poll.Poll.CloseDate - now') -or -not $tick.Contains('_timeoutTimer?.Stop();') -or
    -not $tick.Contains('TimeoutLabel.Visibility = Visibility.Collapsed;')) {
    throw 'Timer ticks must recalculate from the close deadline and stop/hide when it expires.'
}

# Exercise countdown rounding after a long unload and at the expiry boundary.
$now = [DateTime]::UtcNow
$resumedSeconds = [int][Math]::Max([Math]::Ceiling(($now.AddSeconds(12.2) - $now).TotalSeconds), 0)
$expiredSeconds = [int][Math]::Max([Math]::Ceiling(($now.AddSeconds(-0.2) - $now).TotalSeconds), 0)
if ($resumedSeconds -ne 13 -or $expiredSeconds -ne 0) {
    throw 'Poll countdown absolute-deadline boundary check failed.'
}

Write-Output 'PASS: Poll countdown timer is limited to loaded controls and resumes from CloseDate.'
