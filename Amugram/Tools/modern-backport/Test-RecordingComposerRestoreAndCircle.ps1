$ErrorActionPreference = 'Stop'

$chatPath = Join-Path $PSScriptRoot '../../Amugram/Views/ChatView.xaml.cs'
$chat = [IO.File]::ReadAllText((Resolve-Path $chatPath))
$chatXamlPath = Join-Path $PSScriptRoot '../../Amugram/Views/ChatView.xaml'
$chatXaml = [IO.File]::ReadAllText((Resolve-Path $chatXamlPath))
$videoPath = Join-Path $PSScriptRoot '../../Amugram/Controls/Messages/Content/VideoNoteContent.xaml.cs'
$video = [IO.File]::ReadAllText((Resolve-Path $videoPath))
$videoXamlPath = Join-Path $PSScriptRoot '../../Amugram/Controls/Messages/Content/VideoNoteContent.xaml'
$videoXaml = [IO.File]::ReadAllText((Resolve-Path $videoXamlPath))

if ($chat -notmatch '_stickerVisibilityBeforeRecording\s*=\s*ButtonStickers\.Visibility' -or
    $chat -notmatch 'ButtonStickers\.Visibility\s*=\s*Visibility\.Collapsed' -or
    $chat -notmatch 'ButtonStickers\.Visibility\s*=\s*_stickerVisibilityBeforeRecording') {
    throw 'The emoji/sticker action must be hidden only while recording and restored afterward.'
}
if ($chatXaml -notmatch '<canvas:CanvasControl(?=[^>]*\bx:Name="VideoRecordingCanvas")(?=[^>]*\bDraw="VideoRecordingCanvas_Draw")[^>]*/>') {
    throw 'The preview must use the Win2D circle renderer and avoid unsupported XAML clip geometry.'
}
if ($chat -notmatch 'private void CloseVideoReview\(\)[\s\S]{0,900}VideoReviewPanel\.Visibility\s*=\s*Visibility\.Collapsed[\s\S]{0,300}TextFieldPanel\.Visibility\s*=\s*Visibility\.Visible[\s\S]{0,300}btnAttach\.Visibility\s*=\s*Visibility\.Visible' -or
    $chat -notmatch 'private void VoiceButton_RecordingSendCompleted\(object sender, EventArgs e\)[\s\S]{0,3200}btnAttach\.Visibility\s*=\s*_attachVisibilityBeforeRecording') {
    throw 'Cancel, send and recorder terminal paths must restore the paperclip and normal composer row.'
}
if ($chatXaml -match 'VideoRecordingPreviewPanel[\s\S]{0,800}<Border[^>]+MessageBackgroundBrush' -or
    $chatXaml -match 'VideoRecordingPreviewPanel[\s\S]{0,1200}<Canvas[^>]*>[\s\S]{0,1200}EllipseGeometry') {
    throw 'The live preview must not draw a contrasting square/ring mask around the circular feed.'
}
if ($videoXaml -notmatch 'x:Name="VideoSurface"' -or
    $videoXaml -notmatch 'Presenter" CornerRadius="100"' -or
    $video -notmatch 'OldSDK\.Background = null' -or
    $video -match 'VideoSurface\.Clip\s*=\s*new EllipseGeometry') {
    throw 'Sent video notes must use a size-aware circular clip without serializing unsupported XAML clip nodes.'
}

Write-Output 'PASS: recording hides emoji action, restores paperclip paths, uses a Win2D live circle renderer, and retains a transparent rounded sent-note host.'
