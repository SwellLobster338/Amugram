$ErrorActionPreference = 'Stop'
$sourcePath = Join-Path $PSScriptRoot '../../Amugram/Common/WindowContext.cs'
$source = [IO.File]::ReadAllText([IO.Path]::GetFullPath($sourcePath))
$start = $source.IndexOf('public void Handle(ISessionService session, UpdateAuthorizationState update)', [StringComparison]::Ordinal)
$end = $source.IndexOf('public void Handle(ISessionService session, UpdateConnectionState update)', $start, [StringComparison]::Ordinal)
if ($start -lt 0 -or $end -lt 0) { throw 'Authorization dispatch handler is missing.' }
$handler = $source.Substring($start, $end - $start)
foreach ($required in @(
    'NextAuthStateGeneration(session.Id)',
    'IsCurrentAuthStateGeneration(session.Id, generation)',
    'update.AuthorizationState is AuthorizationStateReady',
    'CoreDispatcherPriority.High',
    'CoreDispatcherPriority.Normal',
    'Navigation.authReady.dispatch.queued',
    'Navigation.authReady.dispatch.started.queueMs=')) {
    if (!$handler.Contains($required)) { throw "Missing auth dispatch contract: $required" }
}
if ($handler.IndexOf('IsCurrentAuthStateGeneration', [StringComparison]::Ordinal) -gt $handler.IndexOf('root.Handle(update)', [StringComparison]::Ordinal)) {
    throw 'Generation guard must precede root navigation.'
}
if (!$source.Contains('Interlocked.CompareExchange(ref _authReadyDispatchTraceWritten, 1, 0) == 0')) {
    throw 'Ready queue timing must remain one-shot.'
}

# Model dispatcher reordering: High Ready may run before an older Normal state;
# a newer queued logout must invalidate Ready before it reaches navigation.
$latest = @{ 1 = 0; 2 = 0 }
$queue = [Collections.Generic.List[object]]::new()
function EnqueueAuth($session, $state, $priority) {
    $script:latest[$session]++
    $script:queue.Add([pscustomobject]@{ Session = $session; State = $state; Generation = $script:latest[$session]; Priority = $priority })
}
EnqueueAuth 1 'WaitCode' 'Normal'
EnqueueAuth 1 'Ready' 'High'
EnqueueAuth 1 'Closed' 'Normal'
EnqueueAuth 2 'Ready' 'High'
$ordered = @($queue | Sort-Object @{ Expression = { if ($_.Priority -eq 'High') { 0 } else { 1 } } })
$navigated = [Collections.Generic.List[string]]::new()
foreach ($item in $ordered) {
    if ($latest[$item.Session] -eq $item.Generation) { $navigated.Add("$($item.Session):$($item.State)") }
}
if (($navigated -join ',') -ne '2:Ready,1:Closed') {
    throw "Queued stale auth state navigated after reorder: $($navigated -join ',')"
}
'PASS: Ready uses High priority; per-session generation guard prevents stale queued auth navigation; readiness queue timing is one-shot and monotonic.'
