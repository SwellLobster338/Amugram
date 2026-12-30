$ErrorActionPreference = 'Stop'

$sourcePath = Join-Path $PSScriptRoot '../../Amugram/Services/CallsService.cs'
$source = [IO.File]::ReadAllText((Resolve-Path $sourcePath))

$constructorStart = $source.IndexOf('public VoIPService(', [StringComparison]::Ordinal)
$constructorEnd = $source.IndexOf('private MediaPlayer EnsureMediaPlayer(', $constructorStart, [StringComparison]::Ordinal)
if ($constructorStart -lt 0 -or $constructorEnd -lt $constructorStart) {
    throw 'VoIPService constructor boundary was not found.'
}
$constructor = $source.Substring($constructorStart, $constructorEnd - $constructorStart)
if (-not $constructor.Contains('aggregator.Subscribe(this);') -or
    -not $constructor.Contains('VoIPService.constructor.done') -or
    $constructor.Contains('CreateWatcher(') -or $constructor.Contains('watcher.Start()')) {
    throw 'VoIP must subscribe eagerly but must not enumerate proximity hardware during MainPage construction.'
}

$watcherStart = $source.IndexOf('private void EnsureProximityWatcher()', [StringComparison]::Ordinal)
$watcherEnd = $source.IndexOf('private void OnProximitySensorAdded(', $watcherStart, [StringComparison]::Ordinal)
if ($watcherStart -lt 0 -or $watcherEnd -lt $watcherStart) {
    throw 'A deferred proximity watcher initializer is required.'
}
$watcher = $source.Substring($watcherStart, $watcherEnd - $watcherStart)
if (-not $watcher.Contains('if (_watcher != null) return;') -or
    -not $watcher.Contains('lock (_proximityWatcherLock)') -or
    -not $watcher.Contains('watcher.Added += OnProximitySensorAdded;') -or
    -not $watcher.Contains('_watcher = watcher;') -or
    -not $watcher.Contains('watcher.Start();')) {
    throw 'Proximity watcher creation must be idempotent and preserve Added event delivery.'
}
$sensorStart = $source.IndexOf('private void OnProximitySensorAdded(', [StringComparison]::Ordinal)
$sensorEnd = $source.IndexOf('private void EnableDisplayOnOffController()', $sensorStart, [StringComparison]::Ordinal)
$sensorHandler = $source.Substring($sensorStart, $sensorEnd - $sensorStart)
if (-not $sensorHandler.Contains('_displayControllerRequested') -or
    -not $sensorHandler.Contains('BeginOnUIThread(EnableDisplayOnOffController);')) {
    throw 'A sensor discovered after a call becomes active must still enable screen blanking on the UI thread.'
}

$callStart = $source.IndexOf('public async void Handle(UpdateCall update)', [StringComparison]::Ordinal)
$callEnd = $source.IndexOf('public void Handle(UpdateGroupCall', $callStart, [StringComparison]::Ordinal)
$callHandler = $source.Substring($callStart, $callEnd - $callStart)
if (-not $callHandler.Contains('update.Call.State is CallStatePending') -or
    -not $callHandler.Contains('update.Call.State is CallStateReady') -or
    -not $callHandler.Contains('EnsureProximityWatcher();') -or
    $callHandler.IndexOf('EnsureProximityWatcher();', [StringComparison]::Ordinal) -gt
        $callHandler.IndexOf('if (_call == null', [StringComparison]::Ordinal)) {
    throw 'Pending/ready call updates must start proximity discovery before processing the call, without blocking startup.'
}

'PASS: VoIP call updates remain eagerly subscribed; proximity hardware discovery starts once on the TDLib call path.'
