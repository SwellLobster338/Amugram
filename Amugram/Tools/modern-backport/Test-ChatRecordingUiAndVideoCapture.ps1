$ErrorActionPreference = 'Stop'

$appRoot = Resolve-Path (Join-Path $PSScriptRoot '../../Amugram')
$xaml = [IO.File]::ReadAllText((Join-Path $appRoot 'Views/ChatView.xaml'))
$chatCode = [IO.File]::ReadAllText((Join-Path $appRoot 'Views/ChatView.xaml.cs'))
$recordCode = [IO.File]::ReadAllText((Join-Path $appRoot 'Controls/Chats/ChatRecordButton.cs'))
[xml]$document = $xaml

if ($xaml -notmatch '<Ellipse x:Name="Ellipse"[^>]*Width="56" Height="56"(?![^>]*Margin=)') {
    throw 'The recording/send accent circle must fit inside the 56-DIP control without spilling into the composer row.'
}
if ($chatCode -notmatch '_ellipseVisual\.CenterPoint = new Vector3\(28\);') {
    throw 'The recording accent animation must use the center of the compact 56-DIP circle.'
}
if ($chatCode -notmatch 'VoiceButton_RecordingStopped\(object sender, EventArgs e\)[\s\S]{0,1800}_ellipseVisual\.StartAnimation\("Scale", ellipseAnimation\)[\s\S]{0,900}_ellipseVisual\.Scale = Vector3\.Zero;') {
    throw 'The recording circle must animate out and reset after release/cancel.'
}
if ($chatCode -notmatch 'VoiceButton_RecordingSendCompleted\(object sender, EventArgs e\)[\s\S]{0,1600}_ellipseVisual\.StopAnimation\("Scale"\);\s*_ellipseVisual\.Scale = Vector3\.Zero;') {
    throw 'The terminal recording callback must clear any circle left by an interrupted animation.'
}
if ($chatCode -notmatch 'VoiceButton_RecordingSendCompleted\(object sender, EventArgs e\)[\s\S]{0,2300}TextFieldPanel\.Visibility = Visibility\.Visible;\s*btnAttach\.Visibility = Visibility\.Visible;\s*ButtonsPanel\.Visibility = Visibility\.Visible;') {
    throw 'The paperclip and normal composer row must return after recording/send completion.'
}
if ($chatCode -match 'VoiceButton_RecordingSendCompleted\(object sender, EventArgs e\)[\s\S]{0,2400}AttachExpression\(\);') {
    throw 'The terminal idle reset must not reattach the recording expression and make the accent circle reappear.'
}
if ($recordCode -notmatch '_timer\.Interval = TimeSpan\.FromMilliseconds\(150\);') {
    throw 'The hold threshold should match Android mobile recording and start after 150 ms.'
}
if ($recordCode -notmatch 'record\.permission\.capture-initialize deferred mode=' -or
    $recordCode -match 'capture = new MediaCapture\(\);[\s\S]{0,300}await capture\.InitializeAsync\(settings\);[\s\S]{0,300}capture\.Dispose\(\)') {
    throw 'Unknown permissions must be resolved by the real capture instance without initializing and disposing a duplicate capture first.'
}
if ($xaml -notmatch 'x:Name="VideoRecordingPreviewPanel"[\s\S]{0,800}<canvas:CanvasControl x:Name="VideoRecordingCanvas" Draw="VideoRecordingCanvas_Draw"' -or
    $xaml -match 'Stroke="#99FFFFFF"' -or
    -not ($chatCode.Contains('capture.GetPreviewFrameAsync(destination)') -and $chatCode.Contains('CanvasBitmap.CreateFromSoftwareBitmap')) -or
    -not ($chatCode.Contains('CanvasGeometry.CreateCircle(sender, center, radius)') -and $chatCode.Contains('CreateLayer(1, circle)')) -or
    -not $chatCode.Contains('_videoPreviewTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) }')) {
    throw 'The live camera preview must draw an alpha-clipped circle from recorder frames and stop with the recording lifecycle.'
}
if (-not ($chatCode -match 'private void VoiceButton_RecordingStarted\(object sender, EventArgs e\)[\s\S]{0,400}ButtonCancelRecording\.Visibility = Visibility\.Collapsed;' -and
        $chatCode -match 'private void VoiceButton_RecordingLocked\(object sender, EventArgs e\)[\s\S]{0,500}ButtonCancelRecording\.Visibility = Visibility\.Visible;') -or
    -not ($xaml.Contains('x:Name="ButtonCancelRecording"') -and $xaml.Contains('Background="#D91A3546"')) -or
    -not ($xaml.Contains('x:Name="RecordControls" Grid.Column="2" Margin="0,0,6,0"') -and
        $xaml -match 'x:Name="ButtonCameraSwitch"\s+Grid\.Column="0"' -and
        $xaml -match 'x:Name="ButtonRecord" Grid\.Column="1"' -and
        $xaml -match 'x:Name="btnSendMessage"[\s\S]{0,700}Grid\.Column="2"[\s\S]{0,100}Margin="0,0,6,0"')) {
    throw 'Voice and video recording need an explicit visible cancel action, and the camera selector must join the recording button row without overlapping it.'
}
if (
    $recordCode -notmatch 'await button\.StartVideoPreviewAsync\(_recorder\.m_mediaCapture\)[\s\S]{0,1000}await _recorder\.StartAsync\(\)' -or
    $recordCode -notmatch 'await _button\.StopVideoPreviewAsync\(recorder\.m_mediaCapture\)[\s\S]{0,500}await recorder\.StopAsync\(\)') {
    throw 'Circular live preview must share the recorder capture and stop with the recording lifecycle.'
}
if ($recordCode -notmatch 'record\.gesture release-stop[\s\S]{0,180}StopRecording\(false\);' -or
    $recordCode -notmatch 'if \(mode == ChatRecordMode\.Video && deferVideoSend\)[\s\S]{0,1000}_pendingFile = file;' -or
    $recordCode -notmatch 'await SendAsync\(viewModel, mode, chat, file, recorder\._mirroringPreview') {
    throw 'Releasing a voice/video-note recording must follow Android behavior and immediately submit the recorded file.'
}
if ($xaml -notmatch 'x:Name="ButtonCameraSwitch"' -or $xaml -notmatch 'Click="CameraSwitch_Click"' -or
    $chatCode -notmatch 'VoiceButton_ModeChanged' -or $chatCode -notmatch 'UpdateCameraSwitchVisibility\(\)' -or
    $chatCode -notmatch 'CameraSwitch_Click' -or $chatCode -notmatch 'ToggleCameraFacing\(\)' -or
    $chatCode -notmatch 'ButtonCameraSwitch\.Visibility = btnVoiceMessage\.Mode == ChatRecordMode\.Video && btnVoiceMessage\.IsRecording' -or
    $recordCode -notmatch 'var desiredPanel = button\.UsesFrontCamera' -or
    $recordCode -notmatch 'FindCameraDeviceByPanelAsync\(desiredPanel\)') {
    throw 'Video mode must expose a front/back camera choice before capture and initialize the requested camera.'
}
if ($recordCode -notmatch 'if \(cameraDevice == null\)\s*throw new InvalidOperationException\("No camera capture device is available\."\);' -or
    $recordCode -notmatch 'await m_lowLag\.StartAsync\(\)' -or
    $recordCode -notmatch 'await viewModel\.SendVideoNoteAsync\(chat, file, profile, transform\)') {
    throw 'Video notes must fail visibly when no camera exists and retain camera capture/TDLib send paths.'
}
if ($recordCode -notmatch 'public async Task StopAsync\(\)[\s\S]{0,1200}finally\s*\{[\s\S]{0,450}m_mediaCapture\?\.Dispose\(\)') {
    throw 'Video and voice capture resources must be disposed even when Stop/Finish throws.'
}

Write-Output 'Recording composer reset, explicit cancel action, adjacent in-recording camera selector, Win2D alpha-clipped live preview, front/back camera choice, and Android release-to-send contracts passed. Lumia frame format and cadence remain device checks.'
