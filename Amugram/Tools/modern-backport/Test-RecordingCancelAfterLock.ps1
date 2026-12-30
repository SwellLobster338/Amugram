$ErrorActionPreference = 'Stop'

$root = Resolve-Path (Join-Path $PSScriptRoot '..\..\Amugram')
$button = Get-Content -LiteralPath (Join-Path $root 'Controls\Chats\ChatRecordButton.cs') -Raw
$chat = Get-Content -LiteralPath (Join-Path $root 'Views\ChatView.xaml.cs') -Raw

if ($button -notmatch 'if \(_recordingLocked && _recordingAudioVideo\)[\s\S]{0,500}RecordingLocked\?\.Invoke\(this, EventArgs\.Empty\);') {
    throw 'The record button must report the locked transition only after the lock state is active.'
}
if ($chat -notmatch 'private void VoiceButton_RecordingStarted\(object sender, EventArgs e\)[\s\S]{0,400}ButtonCancelRecording\.Visibility = Visibility\.Collapsed;') {
    throw 'The cancel action must remain hidden while recording is held.'
}
if ($chat -notmatch 'private void VoiceButton_RecordingLocked\(object sender, EventArgs e\)[\s\S]{0,500}ButtonCancelRecording\.Visibility = Visibility\.Visible;') {
    throw 'The cancel action must appear when an upward swipe locks recording.'
}

'PASS: cancel remains hidden during a held recording and appears after the lock transition.'
