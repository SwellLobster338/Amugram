$ErrorActionPreference = 'Stop'

$sourcePath = Join-Path $PSScriptRoot '../../Amugram/Views/MainPage.xaml.cs'
$source = [IO.File]::ReadAllText((Resolve-Path $sourcePath))
$signature = 'private async void GlobalGroupCallPanelLeave_Click('
$start = $source.IndexOf($signature, [StringComparison]::Ordinal)
if ($start -lt 0) { throw 'Global group call leave handler is missing.' }
$open = $source.IndexOf('{', $start)
$depth = 0
$end = -1
for ($i = $open; $i -lt $source.Length; $i++) {
    if ($source[$i] -eq '{') { $depth++ }
    elseif ($source[$i] -eq '}') {
        $depth--
        if ($depth -eq 0) { $end = $i; break }
    }
}
if ($end -lt 0) { throw 'Global group call leave handler has unbalanced braces.' }
$handler = $source.Substring($start, $end - $start + 1)

foreach ($token in @(
    'var callId = _voipService.ActiveGroupCallId;',
    'if (_voipService.ActiveGroupCall?.CanBeManaged == true)',
    'dialog.Commands.Add(leave);',
    'dialog.Commands.Add(end);',
    'dialog.Commands.Add(cancel);',
    'new EndGroupCall(callId)',
    'if (_voipService.ActiveGroupCallId != callId) return;',
    'if (response is Error)',
    '_voipService.LeaveGroupCall();'
)) {
    if (-not $handler.Contains($token)) { throw "Missing group-call action contract: $token" }
}

$send = $handler.IndexOf('new EndGroupCall(callId)', [StringComparison]::Ordinal)
$staleGuard = $handler.IndexOf('if (_voipService.ActiveGroupCallId != callId) return;', $send, [StringComparison]::Ordinal)
$errorCheck = $handler.IndexOf('if (response is Error)', $send, [StringComparison]::Ordinal)
$hidePanel = $handler.IndexOf('SetGlobalGroupCallPanelVisibility(Visibility.Collapsed);', $send, [StringComparison]::Ordinal)
if ($send -lt 0 -or $staleGuard -lt $send -or $errorCheck -lt $staleGuard -or $hidePanel -lt $errorCheck) {
    throw 'The end-all request must recheck the active call before showing an error or closing the panel.'
}

Write-Output 'PASS: group-call end-all flow has permissions, separate leave/cancel and a post-request stale-call guard.'
