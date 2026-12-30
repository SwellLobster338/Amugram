$ErrorActionPreference = 'Stop'

$sourcePath = Join-Path $PSScriptRoot '../../Amugram/Controls/AnimationView.cs'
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

$queue = Extract-Method $source 'private void QueueNativeAnimationCleanup(VideoAnimation animation)'
$worker = Extract-Method $source 'private async Task ProcessNativeCleanupQueueAsync()'
$detach = Extract-Method $source 'private void DetachNativeAnimation()'
$unloaded = Extract-Method $source 'private void OnUnloaded(object sender, RoutedEventArgs e)'
$sourceChanged = Extract-Method $source 'private void OnSourceChanged(string newValue, string oldValue)'
$load = Extract-Method $source 'private Task LoadAnimationAsync(string source, ICanvasResourceCreator device)'
$managedFallback = Extract-Method $source 'private async Task LoadManagedDecoderAsync(string source)'
$seek = Extract-Method $source 'public void SeekToMilliseconds(long milliseconds)'
$inUse = Extract-Method $source 'private bool HasActiveNativeOperations()'
$end = Extract-Method $source 'private void ExitNativeOperation()'

Require ($detach.Contains('lock (_nativeLifetimeSync)') -and $detach.Contains('_animation = null;') -and $detach.Contains('QueueNativeAnimationCleanup(animation);')) 'Native animation must detach atomically against render/seek admission before cleanup is queued.'
Require (-not $queue.Contains('animation.Stop();') -and $queue.Contains('lock (_nativeCleanupSync)') -and $queue.Contains('_pendingNativeCleanup.Enqueue(animation)')) 'Queueing must not invoke native operations on the caller thread.'
Require ($queue.Contains('if (!_nativeCleanupWorkerRunning)') -and $queue.Contains('_nativeCleanupWorkerRunning = true;') -and $queue.Contains('Task.Run(ProcessNativeCleanupQueueAsync)')) 'Only one off-UI cleanup worker may be scheduled for pending decoders.'
Require ($worker.Contains('HasActiveNativeOperations()') -and $worker.Contains('await Task.Delay(10).ConfigureAwait(false)')) 'Cleanup must wait asynchronously off-UI while a native operation is active.'
Require ($worker.Contains('lock (_nativeCleanupSync)') -and $worker.Contains('_nativeCleanupWorkerRunning = false;') -and $worker.Contains('_pendingNativeCleanup.Dequeue()')) 'Worker-empty transition and dequeue must be serialized with enqueue to avoid lost scheduling races.'
Require ($worker.Contains('animation.Stop();') -and $worker.Contains('(animation as IDisposable)?.Dispose();') -and $worker.Contains('MediaTrace.Write("decoder", "state=NATIVE_DISPOSE_"')) 'The worker must stop then dispose only detached native decoders, with failures contained.'
Require ($inUse.Contains('lock (_nativeLifetimeSync)') -and $inUse.Contains('_activeNativeOperations != 0')) 'Native cleanup must observe the active operation counter under its admission lock.'
Require ($end.Contains('lock (_nativeLifetimeSync)') -and $end.Contains('_activeNativeOperations--')) 'Render and seek operations must release their lifetime lease under the shared lock.'
Require ($source.Contains('lock (_nativeLifetimeSync)') -and $source.Contains('_activeNativeOperations++')) 'Render and seek must atomically acquire the decoder and register native use before detachment.'
Require ($unloaded.Contains('DetachNativeAnimation();')) 'Unloading must detach and queue the native decoder.'
Require ($sourceChanged.Contains('if (newValue == null)') -and $sourceChanged.Contains('DetachNativeAnimation();')) 'A null source must detach and queue the native decoder.'
Require ($sourceChanged.Contains('DetachNativeAnimation();') -and $sourceChanged.Contains('_source = newValue;')) 'Changing a non-null source must detach the previous decoder before loading the new source.'
Require ($load.Contains('QueueNativeAnimationCleanup(previous);')) 'A replaced decoder must be queued for deferred cleanup.'
Require ($managedFallback.Contains('DetachNativeAnimation();')) 'Switching to the managed fallback must detach and queue the superseded native decoder.'
Require ($seek.IndexOf('lock (_nativeLifetimeSync)', [StringComparison]::Ordinal) -lt $seek.IndexOf('animation = _animation;', [StringComparison]::Ordinal) -and $seek.Contains('_activeNativeOperations++') -and $seek.Contains('_seekWorkRunning = true;')) 'Seek must atomically capture the active decoder and register in-flight use before detach can proceed.'
Require ($worker.IndexOf('HasActiveNativeOperations()', [StringComparison]::Ordinal) -lt $worker.IndexOf('animation.Stop();', [StringComparison]::Ordinal) -and $worker.IndexOf('animation.Stop();', [StringComparison]::Ordinal) -lt $worker.IndexOf('(animation as IDisposable)?.Dispose();', [StringComparison]::Ordinal)) 'Native stop and dispose must occur only after all admitted native operations exit.'

Write-Output 'PASS: Detached native decoders are stopped and disposed off-UI after all leased render/seek operations exit; admission and cleanup scheduling are synchronized.'
