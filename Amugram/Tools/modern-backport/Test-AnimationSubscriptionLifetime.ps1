$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '../../Amugram')).Path
$view = [IO.File]::ReadAllText((Join-Path $root 'Controls/AnimationView.cs'))
$loop = [IO.File]::ReadAllText((Join-Path $root 'Common/LoopThread.cs'))

function Assert-Pattern([string]$source, [string]$pattern, [string]$message) {
    if ($source -notmatch $pattern) { throw $message }
}

# The shared loop invokes a snapshot outside its subscription lock.
Assert-Pattern $loop '(?s)Volatile.Read\(ref _tickHandlers\).*?foreach \(EventHandler handler in handlers\)' 'Tick snapshot changed'
Assert-Pattern $loop '(?s)Volatile.Read\(ref _invalidateHandlers\).*?foreach \(EventHandler handler in handlers\)' 'Invalidate snapshot changed'
Assert-Pattern $view '(?s)private void OnTick\(.*?if \(!Volatile.Read\(ref _subscribed\)\) return;.*?Invalidate\(\)' 'Paused tick must not decode'
Assert-Pattern $view '(?s)private void OnInvalidate\(.*?if \(!Volatile.Read\(ref _subscribed\)\) return;.*?_canvas\?\.Invalidate\(\)' 'Paused view must not invalidate'
Assert-Pattern $view '(?s)private void Subscribe\(bool subscribe\).*?if \(Volatile.Read\(ref _subscribed\) == subscribe\) return;.*?Volatile.Write\(ref _subscribed, subscribe\);.*?oldTickThread.Tick -=' 'Subscription state must precede handler removal and repeated requests must be inert'
$dispose = [regex]::Match($view, '(?s)public void Dispose\(\).*?(?=private void OnUnloaded)').Value
Assert-Pattern $dispose 'Subscribe\(false\)' 'Disposal must unsubscribe from playback'
Assert-Pattern $dispose '(?s)lock \(_nativeLifetimeSync\).*?_canvasGeneration\+\+.*?_source = null.*?retiredBitmap = _bitmap.*?_bitmap = null' 'Disposal must invalidate pending opens and detach the bitmap'
Assert-Pattern $dispose 'ReleaseRetiredBitmapAsync\(retiredBitmap\)' 'Disposal must retire the detached bitmap'
$video = [IO.File]::ReadAllText((Join-Path $root 'Controls/Messages/Content/VideoStickerContent.xaml.cs'))
Assert-Pattern $video '(?s)if \(_boundFileId != nextFileId\).*?_boundFileId = nextFileId.*?Player.Pause\(\).*?Player.Source = null.*?_decoderSource = null.*?Player.Play\(\)' 'Recycled video must retire the old source and preserve requested playback'
Assert-Pattern $video 'sticker.StickerValue.Id != _boundFileId' 'Late file updates must not bind to a recycled row'
$animated = [IO.File]::ReadAllText((Join-Path $root 'Controls/Messages/Content/AnimatedStickerContent.xaml.cs'))
foreach ($source in @($video, $animated)) {
    $release = [regex]::Match($source, '(?s)private bool Release(?:Video|Animation)Decoder\(\).*?(?=private void Button_Click)').Value
    Assert-Pattern $release '_decoderReleased = true' 'An absent decoder must be marked released'
    if ($release -match '_decoderSource == null\) return false') { throw 'A pending download must not trigger repeated release scans' }
}
Assert-Pattern $animated '(?s)_decoderSource = source;\s*if \(_decoderReleased && Player.IsPlaybackRequested && CanAutoPlay\(\)\)\s*PlayDecoder\(\)' 'A pending playback request must resume when the file arrives'
Assert-Pattern $view '(?s)if \(managed != null\)\s*\{.*?if \(Volatile.Read\(ref _managedPresentationPending\) != 0\) return;\s*var pixels = managed.Next' 'Do not overwrite the managed output buffer while presentation is pending'
$lottie = [IO.File]::ReadAllText((Join-Path $root 'Controls/LottieView.cs'))
Assert-Pattern $animated '_decoderReleased = true' 'TGS must start with a deferred decoder'
Assert-Pattern $animated '(?s)if \(_decoderReleased && Player.IsPlaybackRequested && CanAutoPlay\(\)\)\s*PlayDecoder\(\)' 'Deferred TGS must resume a pending request'
Assert-Pattern $lottie '(?s)private void Subscribe\(bool subscribe\).*?if \(Volatile.Read\(ref _subscribed\) == subscribe\) return;.*?Volatile.Write\(ref _subscribed, subscribe\)' 'TGS subscription must be idempotent'
Assert-Pattern $lottie '(?s)private void OnTick\(.*?if \(!Volatile.Read\(ref _subscribed\)\) return;' 'TGS must skip stale ticks'
Assert-Pattern $lottie '(?s)private void OnInvalidate\(.*?if \(!Volatile.Read\(ref _subscribed\)\) return;' 'TGS must skip stale invalidations'
$diagnosticBlocks = [regex]::Matches($view, '(?s)#if DEBUG \|\| AMUGRAM_DIAGNOSTICS\r?\n.*?#endif')
foreach ($marker in 'RecordManagedFallbackFrame\(pixels\)', 'BeginManagedFallbackDiagnostics\(pixels\)', 'private void RecordManagedFallbackFrame', '\+\+_managedDrawCount') {
    if (-not ($diagnosticBlocks | Where-Object { $_.Value -match $marker })) {
        throw "Fallback frame diagnostic must be excluded from Release: $marker"
    }
}
Write-Host 'PASS: repeated playback requests are inert and captured paused callbacks are skipped.'
