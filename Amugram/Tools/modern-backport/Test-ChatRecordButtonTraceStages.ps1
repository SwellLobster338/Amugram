$ErrorActionPreference = 'Stop'

$path = Join-Path $PSScriptRoot '../../Amugram/Controls/Chats/ChatRecordButton.cs'
$source = [IO.File]::ReadAllText((Resolve-Path $path))

function Get-MethodBody([string]$Text, [string]$Signature) {
    $start = $Text.IndexOf($Signature, [StringComparison]::Ordinal)
    if ($start -lt 0) { throw "Missing method: $Signature" }
    $open = $Text.IndexOf('{', $start)
    if ($open -lt 0) { throw "Missing method body: $Signature" }
    $depth = 0
    for ($i = $open; $i -lt $Text.Length; $i++) {
        if ($Text[$i] -eq '{') { $depth++ }
        elseif ($Text[$i] -eq '}') {
            $depth--
            if ($depth -eq 0) { return $Text.Substring($open, $i - $open + 1) }
        }
    }
    throw "Unclosed method: $Signature"
}

$pressed = Get-MethodBody $source 'protected override void OnPointerPressed(PointerRoutedEventArgs e)'
$released = Get-MethodBody $source 'protected override void OnPointerReleased(PointerRoutedEventArgs e)'
$click = Get-MethodBody $source 'private void OnClick(object sender, RoutedEventArgs e)'
$record = Get-MethodBody $source 'private void RecordAudioVideoRunnable(bool requireHeldPointer = true)'
$permissionCompletion = Get-MethodBody $source 'private void CompletePermissionCheck(Task<bool> task, ChatRecordMode mode, int attemptVersion, bool requireHeldPointer)'
$unloaded = Get-MethodBody $source 'private void OnRecordButtonUnloaded(object sender, RoutedEventArgs e)'
$send = Get-MethodBody $source 'private async Task<bool> SendAsync(DialogViewModel viewModel, ChatRecordMode mode, Chat chat, StorageFile file, bool mirroring, int duration)'
$stop = Get-MethodBody $source 'public async void Stop(DialogViewModel viewModel, bool cancel, bool deferVideoSend, Action<RecordingReviewEventArgs> completed)'
$recordEntry = Get-MethodBody $source 'private void RecordAudioVideoRunnable(bool requireHeldPointer = true)'
if ($source -match 'private\s+async\s+(?:void|Task)\s+(?:OnClick|RecordAudioVideoRunnable|CompletePermissionCheck|CompleteRightsCheck)\s*\(') {
    throw 'ARM recording event handlers and post-await control transitions must not compile into a ChatRecordButton async state machine.'
}
if ($recordEntry -notmatch 'CheckAccessAsync\(mode, dispatcher\)\.ContinueWith' -or
    $click -notmatch 'record\.gesture mode-switch mode=' -or
    $pressed -notmatch '_timer\.Start\(\);') {
    throw 'Rights and device-permission awaits must return through plain task continuations and the UI dispatcher, not a control-capturing async state machine.'
}
if ($recordEntry -notmatch 'HasDeviceAccess\(mode\)' -or
    $recordEntry -notmatch 'CompletePermissionCheck\(null, mode, attemptVersion, requireHeldPointer\)' -or
    $source -notmatch 'private static bool HasDeviceAccess\(ChatRecordMode mode\)' -or
    $source -notmatch 'DeviceAccessStatus\.Allowed') {
    throw 'Already-granted permissions must start synchronously without an async dispatcher continuation.'
}

foreach ($required in @(
    'record.pointer pressed',
    'record.pointer released',
    'record.click mode=',
    'record.rights result=',
    'record.permission.result allowed=True',
    'record.permission.result allowed=False',
    'record.permission.check begin',
    'record.permission.check completed',
    'record.permission.complete entered',
    'record.permission.fast-path allowed=True',
    'record.permission.fast-path failed=exception',
    'record.permission.dispatch queued',
    'record.permission.dispatch entered',
    'record.permission.dispatch failed',
    'record.start requested',
    'record.start failed=exception',
    'record.start skipped=gesture-canceled-or-unloaded',
    'record.capture started',
    'record.capture stopped',
    'record.capture failed',
    'record.capture cancel requested',
    'record.gesture hold-threshold reached',
    'record.gesture release-stop',
    'record.gesture mode-switch mode=',
    'record.gesture release-before-capture'
)) {
    if (-not $source.Contains($required)) { throw "Missing record diagnostic stage: $required" }
}

foreach ($required in @(
    'record.pointer pressed',
    'record.pointer released',
    'record.click mode=',
    'record.rights result=',
    'record.permission.result allowed=True',
    'record.permission.result allowed=False',
    'record.permission.check begin',
    'record.permission.check completed',
    'record.permission.fast-path allowed=True',
    'record.permission.fast-path failed=exception',
    'record.permission.dispatch queued',
    'record.permission.dispatch entered',
    'record.permission.dispatch failed',
    'record.start requested',
    'record.start failed=exception',
    'record.start skipped=gesture-canceled-or-unloaded',
    'record.capture started',
    'record.capture stopped',
    'record.capture failed',
    'record.capture cancel requested'
)) {
    $escaped = [regex]::Escape($required)
    $pattern = 'StartupDiagnostics\.Trace\("' + $escaped
    if ($source -notmatch $pattern) {
        throw "Record diagnostic stage is not written to the device trace: $required"
    }
}

if ($pressed.IndexOf('record.pointer pressed') -gt $pressed.IndexOf('base.OnPointerPressed(e)')) {
    throw 'Pointer press diagnostic must be written before the base button handler can return or route the click.'
}
if ($released.IndexOf('base.OnPointerReleased(e)') -gt $released.IndexOf('record.pointer released')) {
    throw 'Pointer release diagnostic must be recorded after the base button release route.'
}
if ($permissionCompletion.IndexOf('record.permission.complete entered') -gt $permissionCompletion.IndexOf('if (attemptVersion != _recordingAttemptVersion')) {
    throw 'Permission-completion entry must be logged before any stale-attempt guard.'
}
if (-not $source.Contains('Unloaded += OnRecordButtonUnloaded;') -or
    $unloaded -notmatch '_recordingAttemptVersion\+\+' -or
    $unloaded -notmatch 'record\.permission\.cancelled=unloaded') {
    throw 'Unloading the button must invalidate pending permission work and expose a bounded trace stage.'
}
$failureHandler = [regex]::Match($source, 'private void Current_RecordingFailed\(object sender, EventArgs e\)(?<body>[\s\S]*?)\n        }').Groups['body'].Value
if (-not $source.Contains('_recorder.RecordingFailed += Current_RecordingFailed;') -or
    -not $failureHandler.Contains('_recordAudioVideoRunnableStarted = false;') -or
    -not $failureHandler.Contains('RecordingStopped?.Invoke(this, EventArgs.Empty);')) {
    throw 'Recorder start failures need a distinct diagnostic and must still reset the recording UI.'
}
if (-not $source.Contains('var failureStage = "capture-create";') -or
    -not $source.Contains('failureStage = "media-capture-create";') -or
    -not $source.Contains('failureStage = "media-capture-initialize";') -or
    -not $source.Contains('failureStage = "opus-recorder-start";') -or
    -not $source.Contains('record.capture failed stage=" + failureStage + " type=" + ex.GetType().Name + " hresult=0x" + ex.HResult.ToString("X8")') -or
    -not $source.Contains('record.capture initialized') -or
    -not $source.Contains('record.capture opus-started')) {
    throw 'Recorder failures must identify the capture stage and exception type/HRESULT without recording private chat data.'
}
if ($source -match '\b(?:CapturePointer|ReleasePointerCapture)\s*\(' -or
    $pressed -notmatch 'base\.OnPointerPressed\(e\)' -or
    $released -notmatch 'base\.OnPointerReleased\(e\)') {
    throw 'The derived XAML button must leave native pointer capture to ToggleButton to avoid ARM MissingMetadataType casts.'
}
if ($source -notmatch 'private void RestoreAfterRightsFailure\(\)[\s\S]{0,180}record\.rights check=exception[\s\S]{0,100}ClickMode = ClickMode\.Release;') {
    throw 'Rights-check failure must log a bounded stage and restore the next-tap state.'
}
if ($permissionCompletion -notmatch 'record\.start failed=exception[\s\S]*?_recordAudioVideoRunnableStarted = false;[\s\S]*?_recordingAudioVideo = false;[\s\S]*?ClickMode = ClickMode\.Release;[\s\S]*?UpdateRecordingInterface\(\);') {
    throw 'Recorder-start failure must reset recording state and return the button to a usable next-tap state.'
}
if ($stop -notmatch 'await recorder\.StopAsync\(\)[\s\S]*?await SendAsync\(viewModel, mode, chat, file, recorder\._mirroringPreview, \(int\)elapsed\.TotalSeconds\);' -or
    $send -notmatch 'Dispatcher\.DispatchAsync\(async \(\) =>[\s\S]*?await viewModel\.SendVideoNoteAsync' -or
    $send -notmatch 'Dispatcher\.DispatchAsync\(async \(\) =>[\s\S]*?await viewModel\.SendVoiceNoteAsync' -or
    $send -notmatch 'record\.send rejected code=' -or
    $send -notmatch 'record\.send accepted type=' -or
    $send -notmatch 'record\.send failed stage=') {
    throw 'Finished recordings must await the TDLib send path, report rejected/failed sends, and keep voice/video results observable.'
}
if ($stop -notmatch 'finally[\s\S]{0,80}completed\?\.Invoke\(reviewArgs\);' -or
    $source -notmatch 'RecordingSendCompleted\?\.Invoke\(button, EventArgs\.Empty\)' -or
    $source -notmatch 'RecordingSendCompleted;') {
    throw 'The composer must receive a terminal recording/send notification on success, cancel, too-short, or failure paths.'
}
if (-not $permissionCompletion.Contains('requireHeldPointer && (!_pointerIsDown || !_holdThresholdReached)')) {
    throw 'The permission continuation must require the finger to remain held past the record threshold before capture begins.'
}

if ($source -match 'trace=record\.[^"\r\n]*(chatId|userId|messageId|AccountId|text=|caption=)') {
    throw 'Recording trace diagnostics must not include chat/account/message identifiers or content.'
}

'PASS: record pointer/click/rights/permission/start stages are traceable without private identifiers, and denial/failure paths restore the button state.'
