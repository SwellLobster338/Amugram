$ErrorActionPreference = 'Stop'

$pagePath = Join-Path $PSScriptRoot '../../Amugram/Views/VoIPPage.xaml.cs'
$servicePath = Join-Path $PSScriptRoot '../../Amugram/Services/CallsService.cs'
$page = [IO.File]::ReadAllText((Resolve-Path $pagePath))
$service = [IO.File]::ReadAllText((Resolve-Path $servicePath))

if ($page -notmatch 'private async void PrivateCameraSwitch_Click\(object sender, RoutedEventArgs e\)[\s\S]{0,160}if \(_disposed \|\| _voipService == null \|\| PrivateCameraSwitch == null\)') {
    throw 'The call camera action must ignore callbacks after the call page is disposed.'
}
if ($page -notmatch 'PrivateCameraSwitch_Click\(object sender, RoutedEventArgs e\)[\s\S]{0,1000}catch \(Exception error\)[\s\S]{0,500}call\.camera\.switch\.uiError=[\s\S]{0,400}finally[\s\S]{0,220}PrivateCameraSwitch\.IsEnabled = true') {
    throw 'Camera interop failures must be traced and contained without leaving the switch button disabled.'
}
if ($page -notmatch 'var switched = await _voipService\.SwitchPrivateCallCameraAsync\(\);[\s\S]{0,300}if \(!_disposed && switched && _privateLocalVideoSink != null\)') {
    throw 'After an asynchronous switch, avoid touching sinks if the call view has already closed.'
}
if ($service -notmatch 'private async Task<bool> SwitchPrivateCallCameraCoreAsync\(\)[\s\S]{0,6000}catch \(Exception ex\)[\s\S]{0,300}private camera switch failed:') {
    throw 'The service switch path must log and return safely when the capture backend rejects the selected camera.'
}
if ($service -notmatch 'lock \(_groupControllerLock\)[\s\S]{0,500}_groupVideoFrontDeviceId = front\?\.Id[\s\S]{0,350}_groupVideoDeviceIds\.AddRange\(ids\)') {
    throw 'The camera IDs and camera list must be published under the same lock used by both private and group camera switching.'
}
if ($service -notmatch 'CanSwitchPrivateCallCamera[\s\S]{0,700}lock \(_groupControllerLock\)[\s\S]{0,150}_groupVideoDeviceIds\.Count > 1') {
    throw 'The private-call camera availability check must use the camera metadata lock.'
}
if ($service -notmatch 'private async Task<bool> SwitchPrivateCallCameraCoreAsync\(\)[\s\S]{0,3200}var beforeFrames = capture\.CapturedFrameCount[\s\S]{0,500}await Task\.Delay\(1500\)[\s\S]{0,900}targetFrames < beforeFrames \+ 4') {
    throw 'A private-call camera switch must wait for new camera frames before reporting success.'
}
if ($service -notmatch 'private camera switch no frames[\s\S]{0,900}rollbackBeforeFrames[\s\S]{0,700}private camera rollback failed[\s\S]{0,200}SetPrivateCallVideoEnabledCoreAsync\(false\)') {
    throw 'A camera with no output must roll back and disable only local video if rollback also produces no frames.'
}
if ($service -notmatch 'private camera switch begin front=' -or
    $service -notmatch 'private camera switched front=' -or
    $service -notmatch 'frames=" \+ beforeFrames \+ "->" \+ targetFrames') {
    throw 'The private camera switch must leave a start/result breadcrumb in the account call log.'
}

Write-Output 'PASS: private-call camera switch is serialized, checks frame progress, rolls back failed switches, and traces outcomes.'
