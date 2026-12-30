$ErrorActionPreference = 'Stop'

$sourcePath = Join-Path $PSScriptRoot '../../Amugram/Controls/AnimationView.cs'
$source = [IO.File]::ReadAllText((Resolve-Path $sourcePath))

function Extract-Method([string]$text, [string]$signature) {
    $start = $text.IndexOf($signature, [StringComparison]::Ordinal)
    if ($start -lt 0) { throw "Production method is missing: $signature" }
    $open = $text.IndexOf('{', $start)
    $depth = 1
    $index = $open + 1
    while ($index -lt $text.Length -and $depth -gt 0) {
        if ($text[$index] -eq '{') { $depth++ }
        elseif ($text[$index] -eq '}') { $depth-- }
        $index++
    }
    if ($depth -ne 0) { throw "Unbalanced method: $signature" }
    return $text.Substring($start, $index - $start)
}

$sourceChanged = Extract-Method $source 'private void OnSourceChanged(string newValue, string oldValue)'
$schedule = $sourceChanged.IndexOf('_ = LoadAnimationAsync(newValue, device);', [StringComparison]::Ordinal)
$preserve = $sourceChanged.IndexOf('_shouldPlay = _shouldPlay || _subscribed;', [StringComparison]::Ordinal)
$stop = if ($preserve -ge 0) { $sourceChanged.IndexOf('Subscribe(false);', $preserve, [StringComparison]::Ordinal) } else { -1 }
if ($preserve -lt 0 -or $stop -lt $preserve -or $schedule -lt $stop) {
    throw 'Source changes must preserve playback intent, stop idle ticks, then start decoder loading.'
}
if ($sourceChanged.Substring($preserve).Contains('Subscribe(true)')) {
    throw 'Source rebinding must not start loop ticks before the decoder succeeds.'
}

$load = Extract-Method $source 'private Task LoadAnimationAsync(string source, ICanvasResourceCreator device)'
$success = $load.IndexOf('if (AutoPlay || _shouldPlay)', [StringComparison]::Ordinal)
$subscribe = $load.IndexOf('Subscribe(true);', [StringComparison]::Ordinal)
$failedReturn = $load.IndexOf('if (animation == null)', [StringComparison]::Ordinal)
if (-not $load.Contains('if (!_playbackSuppressed && (AutoPlay || _shouldPlay))')) {
    throw 'Native decoder completion must respect a pending Pause before using live AutoPlay/play intent.'
}
$success = $load.IndexOf('if (!_playbackSuppressed && (AutoPlay || _shouldPlay))', [StringComparison]::Ordinal)
if ($failedReturn -lt 0 -or $success -lt $failedReturn -or $subscribe -lt $success) {
    throw 'Only the successful animation-load path may subscribe the loop.'
}
if (-not $load.Contains('var animationTransferred = false;') -or -not $load.Contains('finally') -or -not $load.Contains('animation.Dispose();')) {
    throw 'An animation opened for a recycled/unloaded view must be disposed unless ownership transfers to the control.'
}
if (-not $load.Contains('ex.HResult == unchecked((int)0x80004004) && stale') -or -not $load.Contains('throw;')) {
    throw 'Only E_ABORT from a stale or unloaded source may be suppressed; genuine decoder/render failures must remain visible.'
}
if (-not $load.Contains('!string.Equals(source, _source, StringComparison.OrdinalIgnoreCase) || _canvas == null')) {
    throw 'Stale-load cancellation must be determined from the current source and live canvas.'
}

$play = Extract-Method $source 'public void Play()'
$pause = Extract-Method $source 'public void Pause()'
if (-not $play.Contains('_playbackSuppressed = false;') -or -not $play.Contains('_shouldPlay = true;') -or -not $play.Contains('Subscribe(true);')) {
    throw 'Play before/during decoder loading must preserve an explicit playback request.'
}
if (-not $pause.Contains('_playbackSuppressed = true;') -or -not $pause.Contains('_shouldPlay = false;') -or -not $pause.Contains('Subscribe(false);')) {
    throw 'Pause during decoder loading must cancel an explicit pending playback request.'
}

$sourceCallback = Extract-Method $source 'private static void OnSourceChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)'
if (-not $sourceCallback.Contains('view._playbackSuppressed = false;')) {
    throw 'An actual Source dependency-property change must clear the pending Pause gate.'
}

$unloaded = Extract-Method $source 'private void OnUnloaded(object sender, RoutedEventArgs e)'
if (-not $unloaded.Contains('_shouldPlay = _shouldPlay || _subscribed;')) {
    throw 'Unloaded/reloaded playback intent must remain preserved.'
}

$loopPath = Join-Path $PSScriptRoot '../../Amugram/Common/LoopThread.cs'
$loopSource = [IO.File]::ReadAllText((Resolve-Path $loopPath))
if (-not $loopSource.Contains('public static LoopThread Stories => _stories = _stories ?? new LoopThread(TimeSpan.FromTicks(TimeSpan.TicksPerSecond / 60))')) {
    throw 'Story playback must have a 60 Hz render opportunity without raising the shared animation/sticker cadence.'
}
$subscribe = Extract-Method $source 'private void Subscribe(bool subscribe)'
if (-not $subscribe.Contains('UseStoryPlaybackCadence ? LoopThread.Stories : _thread') -or
    -not $subscribe.Contains('UseStoryPlaybackCadence ? LoopThread.Stories : LoopThread.Animations') -or
    -not $subscribe.Contains('_subscribedTickThread = tickThread;') -or
    -not $subscribe.Contains('_subscribedInvalidateThread = invalidateThread;')) {
    throw 'Story playback must use the 60 Hz timer for both decode and Canvas invalidation, and detach from the exact prior loops.'
}
$mainPath = Join-Path $PSScriptRoot '../../Amugram/Views/MainPage.xaml.cs'
$storyContentPath = Join-Path $PSScriptRoot '../../Amugram/Controls/Messages/Content/StoryContent.cs'
$mainStorySource = [IO.File]::ReadAllText((Resolve-Path $mainPath))
$storyContentSource = [IO.File]::ReadAllText((Resolve-Path $storyContentPath))
if (-not $mainStorySource.Contains('UseStoryPlaybackCadence = true,') -or
    -not $storyContentSource.Contains('UseStoryPlaybackCadence = true,')) {
    throw 'Both full-screen and in-message software Story viewers must request the 60 Hz cadence.'
}

$managed = Extract-Method $source 'private async Task LoadManagedDecoderAsync(string source)'
if (-not $managed.Contains('if (!_playbackSuppressed && (AutoPlay || _shouldPlay))') -or -not $managed.Contains('Subscribe(true);')) {
    throw 'A successful managed fallback must still resume requested autoplay.'
}
if ($source -match '\bis not\b|\?\?=|\busing\s+var\b') { throw 'The change uses syntax newer than C# 7.3.' }

'PASS: AnimationView keeps autoplay intent while loading, subscribes only after decoder success, and remains idle on failed loads.'
