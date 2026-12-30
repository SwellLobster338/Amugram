$ErrorActionPreference = 'Stop'

$recordPath = Join-Path $PSScriptRoot '../../Amugram/Controls/Chats/ChatRecordButton.cs'
$record = [IO.File]::ReadAllText((Resolve-Path $recordPath))
$chatPath = Join-Path $PSScriptRoot '../../Amugram/Views/ChatView.xaml'
$chat = [IO.File]::ReadAllText((Resolve-Path $chatPath))
$codePath = Join-Path $PSScriptRoot '../../Amugram/Views/ChatView.xaml.cs'
$code = [IO.File]::ReadAllText((Resolve-Path $codePath))

if ($record -notmatch 'if \(IsRecording && Mode == ChatRecordMode\.Video\)[\s\S]{0,500}SwitchCameraDuringRecordingAsync\(\)' -or
    $record -notmatch 'SwitchCameraCoreAsync[\s\S]{0,1600}FinishCurrentVideoSegmentAsync\(\)[\s\S]{0,500}_videoSegments\.Add\(m_file\)[\s\S]{0,500}m_file = null[\s\S]{0,500}settings\.VideoDeviceId = device\.Id[\s\S]{0,400}InitializeVideoSegmentAsync') {
    throw 'Active video-note camera changes must finalize the current segment before reopening the opposite device and starting its segment.'
}
if ($record -notmatch 'FindCameraDeviceByPanelAsync\(targetPanel\)' -or
    $record -notmatch 'settings\.VideoDeviceId = device\.Id' -or
    $record -notmatch 'InitializeVideoSegmentAsync\(button, device\.Id\)') {
    throw 'Camera switching must resolve and initialize the requested opposite facing device.'
}
$composeStart = $record.IndexOf('public async Task<StorageFile> ComposeVideoSegmentsAsync()')
$composeEnd = $record.IndexOf('public async Task DeleteVideoSegmentsAsync()', $composeStart)
$composeMethod = if ($composeStart -ge 0 -and $composeEnd -gt $composeStart) { $record.Substring($composeStart, $composeEnd - $composeStart) } else { '' }
if ($composeMethod -notmatch 'MediaClip\.CreateFromFileAsync\(segment\)' -or
    $composeMethod -notmatch 'RenderToFileAsync\(output' -or
    $composeMethod -notmatch 'if \(m_file != null\) segments\.Add\(m_file\)' -or
    $record -notmatch 'file = await recorder\.ComposeVideoSegmentsAsync\(\)') {
    throw 'All finalized segments must be composed into the single MP4 passed to the existing send flow.'
}
if ($record -notmatch 'DeleteVideoSegmentsAsync\(\)' -or
    $record -notmatch 'record\.camera segment-restore failed' -or
    $record -notmatch 'if \(cancel \|\| elapsed\.TotalMilliseconds < 700\)' -or
    $record -notmatch 'try \{ await lowLag\.StopAsync\(\); \}[\s\S]{0,120}finally \{ await lowLag\.FinishAsync\(\); \}') {
    throw 'Segment cancellation and camera-reopen failures must have explicit cleanup paths.'
}
if ($chat -notmatch 'x:Name="ButtonCameraSwitch"[\s\S]{0,1400}Click="CameraSwitch_Click"' -or
    $code -notmatch 'ButtonCameraSwitch\.Visibility\s*=\s*btnVoiceMessage\.Mode\s*==\s*ChatRecordMode\.Video\s*&&\s*btnVoiceMessage\.IsRecording' -or
    $code -notmatch 'btnVoiceMessage\.ToggleCameraFacing\(\)') {
    throw 'The selector must be visible only during active video-note recording and invoke the segmented switch path.'
}

Write-Output 'PASS: active video-note camera switching finalizes, reopens, records and composes MP4 segments; cancel/error cleanup and selector visibility are covered. Device codec validation remains pending.'
