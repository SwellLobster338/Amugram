$ErrorActionPreference = 'Stop'

$path = Join-Path $PSScriptRoot '../../Amugram/Services/CallsService.cs'
$source = [IO.File]::ReadAllText((Resolve-Path $path))
$appPath = Join-Path $PSScriptRoot '../../Amugram/App.xaml.cs'
$appSource = [IO.File]::ReadAllText((Resolve-Path $appPath))

if ($source -notmatch 'IVoIPService,\s*IHandle<UpdateWindowActivated>' -or
    $source -notmatch 'public\s+void\s+Handle\(UpdateWindowActivated update\)' -or
    $source -notmatch 'if\s*\(_windowIsActive\)[\s\S]*?ClearIncomingCallNotification\(call\.Id\)' -or
    $source -notmatch 'State is CallStatePending && isSelectedSession && !_windowIsActive') {
    throw 'Incoming call presentation must suppress the system notification in foreground and retain it for the selected account in background.'
}

if ($source -notmatch 'SessionId == SettingsService\.Current\.ActiveSession' -or
    $source -notmatch 'call UI/native start skipped for inactive session' -or
    $source -notmatch 'call UI skipped for inactive session') {
    throw 'Private call setup and UI must be scoped to the currently selected account.'
}

if ($source -notmatch 'await RefreshCallAudioOutputsAsync\(\);[\s\S]*?var descriptor = new VoipDescriptor' -or
    $source -notmatch 'AudioRoutingEndpoint\.Earpiece') {
    throw 'Resolve and apply the default earpiece route before starting the private call controller.'
}

if ($appSource -notmatch 'push\.background\.raw\.route receiver=[\s\S]*?TLContainer\.Current\.Resolve<IVoIPService>\(session\.Value\);[\s\S]*?ProcessPushNotification\(notification\.Content\)') {
    throw 'Resolve the routed session VoIP handler before processing a raw push, so background UpdateCall events are observed without opening the UI.'
}

Write-Output 'Call session routing, foreground incoming-call presentation, and pre-start audio route source contract passed.'
