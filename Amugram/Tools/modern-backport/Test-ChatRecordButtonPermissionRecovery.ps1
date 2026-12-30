$ErrorActionPreference = 'Stop'
$path = Join-Path $PSScriptRoot '../../Amugram/Controls/Chats/ChatRecordButton.cs'
$source = [IO.File]::ReadAllText((Resolve-Path $path))
$xamlPath = Join-Path $PSScriptRoot '../../Amugram/Views/ChatView.xaml'
$xaml = [IO.File]::ReadAllText((Resolve-Path $xamlPath))

if ($source -notmatch 'record\.rights result=unavailable' -or
    $source -notmatch 'private void OnClick\(object sender, RoutedEventArgs e\)[\s\S]{0,2500}Mode = Mode == ChatRecordMode\.Video \? ChatRecordMode\.Voice : ChatRecordMode\.Video') {
    throw 'A short tap must switch mode without starting capture or a rights request.'
}
if ($source -notmatch 'if \(restricted\)[\s\S]{0,300}ClickMode = ClickMode\.Release;[\s\S]{0,100}return;') {
    throw 'Missing ClickMode recovery when media sending is restricted.'
}
if ($source -notmatch 'CheckAccessAsync\(mode, dispatcher\)\.ContinueWith' -or
    $source -notmatch 'button\.CompletePermissionCheck\(task, mode, attemptVersion, requireHeldPointer\)' -or
    $source -notmatch 'private void CompletePermissionCheck\(Task<bool> task, ChatRecordMode mode, int attemptVersion, bool requireHeldPointer\)' -or
    $source -notmatch 'record\.permission\.result allowed=False[\s\S]{0,300}ClickMode = ClickMode\.Release') {
    throw 'Permission completion must be dispatched to UI without a control-capturing async state machine and restore ClickMode on denial.'
}
if ($source -notmatch 'private static bool CanSendRecording\(ChatPermissions permissions, ChatRecordMode mode\)[\s\S]{0,350}permissions\.CanSendVideoNotes[\s\S]{0,120}permissions\.CanSendVoiceNotes') {
    throw 'Voice and video recording must check their matching chat permission.'
}
if ($source -notmatch 'private readonly bool _hasRecordVideo = true;' -or
    $source -notmatch 'private void OnClick\(object sender, RoutedEventArgs e\)[\s\S]{0,2500}Mode = Mode == ChatRecordMode\.Video \? ChatRecordMode\.Voice : ChatRecordMode\.Video' -or
    $source -notmatch '_timer\.Interval = TimeSpan\.FromMilliseconds\(150\);[\s\S]{0,1300}record\.gesture hold-threshold reached') {
    throw 'A short release must only switch voice/video mode; recording may start only after an uninterrupted hold threshold.'
}
if ($source -notmatch 'base\.OnPointerPressed\(e\);[\s\S]{0,300}ToggleButton owns pointer capture' -or
    $source -match '\b(?:CapturePointer|ReleasePointerCapture)\s*\(') {
    throw 'The base ToggleButton must own pointer capture; redundant WinRT capture calls can throw MissingMetadataType on ARM Release.'
}
if ($source -notmatch 'protected override void OnPointerReleased\(PointerRoutedEventArgs e\)[\s\S]{0,700}_pointerIsDown = false;[\s\S]{0,900}base\.OnPointerReleased\(e\);[\s\S]{0,1200}_holdThresholdReached = false;') {
    throw 'Pointer release must invalidate pending permission work before the release-click toggles mode or stops a recording.'
}
if ($source -notmatch 'protected override void OnPointerCanceled\(PointerRoutedEventArgs e\)[\s\S]{0,500}_recordingAttemptVersion\+\+[\s\S]{0,250}OnRelease\(\);') {
    throw 'Canceling a touch gesture must stop its recording attempt and release any started recording.'
}
if ($source -notmatch 'protected override void OnPointerCaptureLost\(PointerRoutedEventArgs e\)[\s\S]{0,600}_recordingAttemptVersion\+\+[\s\S]{0,250}OnRelease\(\);') {
    throw 'Unexpected pointer capture loss must cancel the pending attempt and release a hold recording.'
}
if (-not $source.Contains('_pointerReleaseCompleted = true;') -or
    -not $source.Contains('if (_releasingPointerCapture || _pointerReleaseCompleted)') -or
    -not $source.Contains('_pointerReleaseCompleted = false;') -or
    $source.IndexOf('protected override void OnPointerReleased') -gt $source.IndexOf('_pointerReleaseCompleted = true;') -or
    $source.IndexOf('protected override void OnPointerPressed') -gt $source.IndexOf('_pointerReleaseCompleted = false;') -or
    $source.IndexOf('protected override void OnPointerCaptureLost') -gt $source.IndexOf('if (_releasingPointerCapture || _pointerReleaseCompleted)')) {
    throw 'A delayed capture-lost event after a completed release must not invalidate an in-flight permission check; a new press must reset the suppression.'
}
if ($source -notmatch 'attemptVersion != _recordingAttemptVersion') {
    throw 'A permission check that finishes after gesture cancellation must not start microphone or camera capture.'
}
if ($source -notmatch 'private void Current_RecordingFailed\(object sender, EventArgs e\)[\s\S]{0,800}_recordAudioVideoRunnableStarted = false;[\s\S]{0,250}_recordingLocked = false;[\s\S]{0,500}if \(recordInterfaceState != 0\)[\s\S]{0,250}UpdateRecordingInterface\(\);[\s\S]{0,300}RecordingStopped\?\.Invoke\(this, EventArgs\.Empty\);') {
    throw 'Capture failure before RecordingStarted must clear pending/locked state and notify ChatView to restore its composer.'
}
if ($source -notmatch 'Unloaded \+= OnRecordButtonUnloaded;' -or
    $source -notmatch 'private void OnRecordButtonUnloaded\(object sender, RoutedEventArgs e\)[\s\S]{0,300}_recordingAttemptVersion\+\+') {
    throw 'A permission check that finishes after the button unloads must be invalidated without relying on IsLoaded.'
}
if ($source -match '!IsLoaded') {
    throw 'Do not read the WinRT IsLoaded property from the permission completion path; it caused the ARM invalid cast.'
}
if ($source -notmatch 'private static async Task<bool> CheckAccessAsync\(ChatRecordMode mode, CoreDispatcher dispatcher\)' -or
    $source -notmatch 'private static Task<bool> CheckDeviceAccessAsync\(bool audio, ChatRecordMode mode, CoreDispatcher dispatcher\)') {
    throw 'Permission awaits must stay in static helpers so their generated async state machines do not retain the custom WinRT button instance.'
}
if ($source -match 'private\s+async\s+(?:void|Task)\s+(?:OnClick|RecordAudioVideoRunnable|CompleteRightsCheck|CompletePermissionCheck)\s*\(' -or
    $source -notmatch 'private static void StartRecordingRightsCheck\(' -or
    $source -notmatch 'rightsTask\.ContinueWith\(task =>' ) {
    throw 'Recording rights and permission continuations must not retain ChatRecordButton in an async state machine.'
}
if ($source -notmatch 'public void CancelRecording\(\)[\s\S]{0,180}_recordingAttemptVersion\+\+[\s\S]{0,200}_timer\.Stop\(\)') {
    throw 'CancelRecording must invalidate outstanding permission checks and stop the delayed mode timer.'
}
if ($xaml -notmatch '<Grid x:Name="ButtonRecord" Width="56" Height="56"[\s\S]{0,1200}<chats:ChatRecordButton[\s\S]{0,180}Width="56"[\s\S]{0,80}Height="56"') {
    throw 'The voice/video recording control must keep a 56-DIP touch target in the composer.'
}
'PASS: voice/video button checks distinct permissions, has a 56-DIP touch target, preserves press/hold/release, and cancels pending capture on touch cancellation or unload.'
