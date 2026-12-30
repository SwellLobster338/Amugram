$ErrorActionPreference = 'Stop'

$repo = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$xaml = Get-Content -LiteralPath (Join-Path $repo 'Amugram/Views/ChatView.xaml') -Raw
$code = Get-Content -LiteralPath (Join-Path $repo 'Amugram/Views/ChatView.xaml.cs') -Raw

foreach ($name in @('VideoReviewPanel', 'VideoRecordingPreviewPanel')) {
    $pattern = '<Grid\s+x:Name="' + [regex]::Escape($name) + '"\s+x:DeferLoadStrategy="Lazy"'
    if ($xaml -notmatch $pattern) {
        throw "The rarely used video subtree '$name' must be lazily deferred in XAML."
    }
}

if ($code -notmatch '(?s)private bool EnsureVideoReviewUiLoaded\(\).*?FindName\(nameof\(VideoReviewPanel\)\) is Grid') {
    throw 'Video review realization must use the Win10 15063-supported FindName path.'
}
if ($code -notmatch '(?s)private bool EnsureVideoRecordingPreviewUiLoaded\(\).*?FindName\(nameof\(VideoRecordingPreviewPanel\)\) is Grid') {
    throw 'Video recording preview realization must use the Win10 15063-supported FindName path.'
}
foreach ($handler in @('VoiceButton_RecordingReadyForReview', 'VoiceButton_VideoPreviewStarting')) {
    $method = [regex]::Match($code, '(?s)private (?:async )?void ' + [regex]::Escape($handler) + '\([^)]*\)(?<body>.*?)(?=\r?\n\s*private )')
    if (-not $method.Success) { throw "Could not locate event handler '$handler'." }
    if ($handler -eq 'VoiceButton_RecordingReadyForReview') {
        $ensure = 'EnsureVideoReviewUiLoaded'
    } else {
        $ensure = 'EnsureVideoRecordingPreviewUiLoaded'
    }
    $body = $method.Groups['body'].Value
    $ensureIndex = $body.IndexOf($ensure, [StringComparison]::Ordinal)
    $firstPanelUse = $body.IndexOf('Video' + $(if ($handler -eq 'VoiceButton_RecordingReadyForReview') { 'ReviewPanel' } else { 'RecordingPreviewPanel' }), [StringComparison]::Ordinal)
    if ($ensureIndex -lt 0 -or ($firstPanelUse -ge 0 -and $ensureIndex -gt $firstPanelUse)) {
        throw "Handler '$handler' must realize its deferred subtree before first access."
    }
}
if ($code -notmatch '(?s)VoiceButton_VideoPreviewStopping\([^)]*\).*?VideoRecordingPreviewPanel != null.*?await e\.Capture\.StopPreviewAsync\(\)') {
    throw 'Stopping the camera must still stop capture, without realizing the lazy preview UI just for cleanup.'
}

if ($code -notmatch 'VideoReviewPanel != null && VideoReviewPanel\.Visibility == Visibility\.Visible') {
    throw 'Unload handling must tolerate a chat which never needed the lazy video review UI.'
}
if ($code -notmatch '\(VideoReviewPanel != null && VideoReviewPanel\.Visibility == Visibility\.Visible\)') {
    throw 'Composer visibility refresh must tolerate an unrealized video review UI.'
}

Write-Output 'PASS: hidden recording/review video trees are deferred, realized before use, and safe when never opened on Windows 10 Mobile 15063.'
