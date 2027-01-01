param()
$ErrorActionPreference = 'Stop'
$source = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Services/CallsService.cs'))
$start = $source.IndexOf('public VoIPService(')
$end = $source.IndexOf('private void EnsureCallAudioDeviceWatcher()', $start)
if ($start -lt 0 -or $end -le $start) { throw 'VoIP constructor not found.' }
$constructor = $source.Substring($start, $end - $start)
if ($constructor.Contains('EnsureCallAudioDeviceWatcher()')) { throw 'Audio watcher still starts during construction.' }
if (!$constructor.Contains('aggregator.Subscribe(this)')) { throw 'Incoming call subscription must remain eager.' }
$start = $source.IndexOf('public async void Handle(UpdateCall update)')
$end = $source.IndexOf('public void Handle(UpdateNewCallSignalingData', $start)
if ($start -lt 0 -or $end -le $start) { throw 'Call handler not found.' }
$handler = $source.Substring($start, $end - $start)
if (!$handler.Contains('if (update.Call.State is CallStatePending || update.Call.State is CallStateReady)') -or
    !$handler.Contains('if (isSelectedSession) EnsureCallAudioDeviceWatcher();')) { throw 'Private call must start the watcher.' }
$start = $source.IndexOf('public async Task JoinGroupCallAsync(Chat chat)')
$end = $source.IndexOf('public void LeaveGroupCall()', $start)
if ($start -lt 0 -or $end -le $start) { throw 'Group call entry not found.' }
if (!$source.Substring($start, $end - $start).Contains('EnsureCallAudioDeviceWatcher();')) { throw 'Group call must start the watcher.' }
'PASS: audio device watcher is deferred until a private or group call.'
