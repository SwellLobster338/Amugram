$ErrorActionPreference = 'Stop'

$sourcePath = Join-Path $PSScriptRoot '../../Amugram/Common/LoopThread.cs'
$source = [IO.File]::ReadAllText((Resolve-Path $sourcePath))

function Require([bool]$condition, [string]$message) {
    if (-not $condition) { throw $message }
}

function Extract-Method([string]$text, [string]$signature) {
    $start = $text.IndexOf($signature, [StringComparison]::Ordinal)
    Require ($start -ge 0) "Missing method: $signature"
    $open = $text.IndexOf('{', $start)
    $depth = 0
    for ($i = $open; $i -lt $text.Length; $i++) {
        if ($text[$i] -eq '{') { $depth++ }
        elseif ($text[$i] -eq '}') {
            $depth--
            if ($depth -eq 0) { return $text.Substring($start, $i - $start + 1) }
        }
    }
    throw "Unbalanced method: $signature"
}

$onTick = Extract-Method $source 'private void OnTick(object state)'
$onInvalidate = Extract-Method $source 'private void OnInvalidate(object sender, object e)'
$snapshot = Extract-Method $source 'private static EventHandler[] CreateHandlerSnapshot(EventHandler handlers)'
$tickEvent = Extract-Method $source 'public event EventHandler Tick'
$invalidateEvent = Extract-Method $source 'public event EventHandler Invalidate'

Require ($onTick -notmatch 'GetInvocationList|new Delegate\[0\]') 'Tick dispatch must not allocate a delegate list on each callback.'
Require ($onInvalidate -notmatch 'GetInvocationList|new Delegate\[0\]') 'Invalidate dispatch must not allocate a delegate list on each callback.'
Require ($onTick.Contains('Volatile.Read(ref _tickHandlers)') -and $onInvalidate.Contains('Volatile.Read(ref _invalidateHandlers)')) 'Each callback must dispatch from the cached typed handler snapshot.'
Require ($onTick.Contains('Interlocked.Exchange(ref _dropTick, 1)') -and $onTick.Contains('Volatile.Write(ref _dropTick, 0)')) 'Tick reentrancy must be guarded atomically and released in finally.'
Require ($onInvalidate.Contains('Interlocked.Exchange(ref _dropInvalidate, 1)') -and $onInvalidate.Contains('Volatile.Write(ref _dropInvalidate, 0)')) 'Invalidate reentrancy must be guarded atomically and released in finally.'
Require ($onTick.Contains('catch (Exception error)') -and $onTick.Contains('animation.tick: ') -and $onInvalidate.Contains('catch (Exception error)') -and $onInvalidate.Contains('animation.invalidate: ')) 'Handler exceptions must remain isolated and diagnosed per callback.'
Require ($snapshot.Contains('handlers.GetInvocationList()') -and $snapshot.Contains('new EventHandler[invocationList.Length]') -and $snapshot.Contains('(EventHandler)invocationList[i]')) 'Subscription changes must create a typed immutable handler snapshot.'
Require ($tickEvent.Contains('lock (_tickLock)') -and $tickEvent.Contains('_tick += value') -and $tickEvent.Contains('_tick -= value') -and $tickEvent.Contains('_timerTick.Change(TimeSpan.Zero, _interval)') -and $tickEvent.Contains('_timerTick.Change(Timeout.Infinite, Timeout.Infinite)')) 'Tick subscription changes must preserve serialized ordering and timer start/stop behavior.'
Require ($invalidateEvent.Contains('lock (_invalidateLock)') -and $invalidateEvent.Contains('_invalidate += value') -and $invalidateEvent.Contains('_invalidate -= value') -and $invalidateEvent.Contains('_timerInvalidate.Start()') -and $invalidateEvent.Contains('_timerInvalidate.Stop()')) 'Invalidate subscription changes must preserve serialized ordering and timer start/stop behavior.'

Write-Output 'PASS: LoopThread dispatch uses cached typed snapshots, atomic reentrancy guards, isolated handlers, and preserved timer lifecycle.'
