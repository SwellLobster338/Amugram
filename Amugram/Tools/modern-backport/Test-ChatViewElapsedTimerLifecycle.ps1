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
$recordingStarted = Get-MethodBody $source 'private void VoiceButton_RecordingStarted('
$recordingStopped = Get-MethodBody $source 'private void VoiceButton_RecordingStopped('

if (-not $loaded.Contains('if (btnVoiceMessage.IsRecording)') -or -not $loaded.Contains('_elapsedTimer.Start();')) {
    throw 'Returning to a loaded chat with an active recording must resume its elapsed-time display.'
}
if (-not $unloaded.Contains('_isLoaded = false;') -or -not $unloaded.Contains('_elapsedTimer.Stop();')) {
    throw 'Unloading ChatView must stop 100 ms elapsed-label UI wakeups.'
}
$start = $recordingStarted.IndexOf('batch.Completed +=', [StringComparison]::Ordinal)
$stop = $recordingStarted.IndexOf('batch.End();', $start, [StringComparison]::Ordinal)
if ($start -lt 0 -or $stop -le $start) { throw 'Recording start animation completion could not be located.' }
$completion = $recordingStarted.Substring($start, $stop - $start)
if (-not $completion.Contains('if (_isLoaded && btnVoiceMessage.IsRecording)') -or
    -not $completion.Contains('_elapsedTimer.Start();')) {
    throw 'The recording start animation must not re-enable the timer after the view unloads.'
}
if (-not $recordingStopped.Contains('_elapsedTimer.Stop();')) {
    throw 'Stopping recording must continue to stop its timer.'
}
if (-not $source.Contains('_elapsedTimer.Interval = TimeSpan.FromMilliseconds(100);')) {
    throw 'This lifecycle check expects the existing recording-only 100 ms display timer.'
}

Write-Output 'PASS: elapsed timer wakes only for a loaded ChatView with active recording.'
