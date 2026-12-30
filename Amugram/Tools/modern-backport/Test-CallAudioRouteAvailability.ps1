$ErrorActionPreference = 'Stop'

$sourcePath = Join-Path $PSScriptRoot '../../Amugram/Services/CallsService.cs'
$source = [IO.File]::ReadAllText((Resolve-Path $sourcePath))

if ($source -notmatch 'if\s*\(!route\.HasValue\)\s*continue;') {
    throw 'Unknown audio endpoints must not be exposed as headset choices.'
}
if ($source -notmatch 'route\.Value;[\s\S]*?Key\s*=\s*kind\s*==\s*AudioRoutingEndpoint\.Earpiece\s*\?\s*"CallAudioEarpiece"[\s\S]*?:\s*"CallAudioHeadset"' -or
    $source -notmatch 'value\.Contains\("headphone"\)\s*\|\|\s*value\.Contains\("headset"\)[\s\S]*?return AudioRoutingEndpoint\.Default;') {
    throw 'Only classified earpiece, speaker, Bluetooth, or headset endpoints may enter the route menu.'
}
if ($source -notmatch 'selected\s*=\s*outputs\.FirstOrDefault\(x\s*=>\s*x\.Route\s*==\s*AudioRoutingEndpoint\.Earpiece\)\s*\?\?\s*outputs\.FirstOrDefault\(x\s*=>\s*x\.Route\s*!=\s*AudioRoutingEndpoint\.Speakerphone\)') {
    throw 'An unset route must prefer the earpiece over the loudspeaker.'
}
if ($source -notmatch 'Apply the earpiece as a real endpoint selection' -or
    $source -notmatch 'SelectCallAudioOutputAsync\(AudioRoutingManager\.GetDefault\(\), fallback\.Route, fallback\.Id\)') {
    throw 'The default earpiece must be applied to the call audio engine, not only shown in UI.'
}
if ($source -notmatch 'Re-enumerate outputs every time the route picker opens') {
    throw 'The route picker must refresh available endpoints when opened.'
}
if ($source -notmatch 'DeviceInformation\.CreateWatcher\(MediaDevice\.GetAudioRenderSelector\(\)\)' -or
    $source -notmatch 'watcher\.Removed\s*\+=\s*OnCallAudioDeviceRemoved' -or
    $source -notmatch 'QueueCallAudioDeviceRefresh\("removed"\)' -or
    $source -notmatch 'await RefreshCallAudioOutputsAsync\(\)') {
    throw 'Active calls must refresh route availability when a render endpoint is removed.'
}

Write-Output 'Call audio route availability and earpiece-default contracts passed.'
