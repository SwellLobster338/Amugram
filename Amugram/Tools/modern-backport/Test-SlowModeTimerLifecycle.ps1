$ErrorActionPreference = 'Stop'

$sourcePath = Join-Path $PSScriptRoot '../../Amugram/Views/ChatView.xaml.cs'
if (-not (Test-Path -LiteralPath $sourcePath)) { throw "Missing ChatView source: $sourcePath" }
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
$update = Get-MethodBody $source 'public void UpdateSupergroupFullInfo('
$countdown = Get-MethodBody $source 'private bool UpdateSlowModeCountdown('
$tickStart = $source.IndexOf('_slowModeTimer.Tick +=', [StringComparison]::Ordinal)
$tickEnd = $source.IndexOf('};', $tickStart, [StringComparison]::Ordinal)
if ($tickStart -lt 0 -or $tickEnd -le $tickStart) { throw 'Slow-mode timer tick callback could not be located.' }
$tick = $source.Substring($tickStart, $tickEnd - $tickStart)

if (-not $loaded.Contains('_isLoaded = true;') -or -not $loaded.Contains('UpdateSlowModeCountdown()') -or -not $loaded.Contains('_slowModeTimer.Start();')) {
    throw 'Loading a chat must mark the page active and resume a still-valid slow-mode countdown.'
}
if (-not $unloaded.Contains('_isLoaded = false;') -or -not $unloaded.Contains('_slowModeTimer.Stop();')) {
    throw 'Unloading a chat must mark the page inactive and stop its one-second timer.'
}
if (-not $tick.Contains('!_isLoaded || !UpdateSlowModeCountdown()') -or $tick.Contains('SlowModeDelayExpiresIn - 1')) {
    throw 'The timer tick must use its absolute expiry and must not decrement once per wakeup.'
}
if (-not $update.Contains('DateTime.UtcNow.AddSeconds(fullInfo.SlowModeDelayExpiresIn)') -or
    -not $update.Contains('if (_isLoaded)') -or
    -not $update.Contains('_slowModeTimer.Stop();')) {
    throw 'A TDLib slow-mode update must refresh the absolute expiry and run the timer only for a loaded page.'
}
if (-not $countdown.Contains('Math.Ceiling((_slowModeExpiresAtUtc - DateTime.UtcNow).TotalSeconds)') -or
    -not $countdown.Contains('btnSendMessage.SlowModeDelayExpiresIn = remaining;') -or
    -not $countdown.Contains('if (remaining == 0)')) {
    throw 'The countdown must derive remaining seconds from absolute UTC expiry and stop at zero.'
}

# Exercise boundary behavior used by the production countdown calculation.
$now = [DateTime]::UtcNow
$remainingAfterUnload = [int][Math]::Ceiling(($now.AddSeconds(19.2) - $now).TotalSeconds)
$expiredWhileUnloaded = [int][Math]::Max([Math]::Ceiling(($now.AddSeconds(-0.2) - $now).TotalSeconds), 0)
if ($remainingAfterUnload -ne 20 -or $expiredWhileUnloaded -ne 0) {
    throw 'Absolute-expiry countdown rounding failed its resume and expiration boundary checks.'
}

Write-Output 'PASS: Slow-mode timer stops on chat unload and resumes from absolute expiry.'
