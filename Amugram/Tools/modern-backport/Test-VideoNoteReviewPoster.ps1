$ErrorActionPreference = 'Stop'

$xamlPath = Join-Path $PSScriptRoot '../../Amugram/Views/ChatView.xaml'
$codePath = Join-Path $PSScriptRoot '../../Amugram/Views/ChatView.xaml.cs'
$recordPath = Join-Path $PSScriptRoot '../../Amugram/Controls/Chats/ChatRecordButton.cs'
$bubblePath = Join-Path $PSScriptRoot '../../Amugram/Controls/Messages/MessageBubble.xaml.cs'
$videoNoteCodePath = Join-Path $PSScriptRoot '../../Amugram/Controls/Messages/Content/VideoNoteContent.xaml.cs'
$xamlText = [IO.File]::ReadAllText((Resolve-Path $xamlPath))
$code = [IO.File]::ReadAllText((Resolve-Path $codePath))
$record = [IO.File]::ReadAllText((Resolve-Path $recordPath))
$bubble = [IO.File]::ReadAllText((Resolve-Path $bubblePath))
$videoNoteXaml = [IO.File]::ReadAllText((Resolve-Path (Join-Path $PSScriptRoot '../../Amugram/Controls/Messages/Content/VideoNoteContent.xaml')))
$videoNoteCode = [IO.File]::ReadAllText((Resolve-Path $videoNoteCodePath))
[xml]$xaml = $xamlText

$poster = $xaml.SelectSingleNode("//*[local-name()='Image' and @*[local-name()='Name']='VideoReviewPoster']")
if ($null -eq $poster) { throw 'Video-note review must provide a first-frame poster.' }
$roundedHost = $poster.ParentNode.ParentNode
if ($roundedHost.LocalName -ne 'Border' -or $roundedHost.GetAttribute('CornerRadius') -ne '10') {
    throw 'The first-frame poster and player must stay clipped by the rounded review thumbnail host.'
}
if ($code -notmatch 'MediaComposition\(\)[\s\S]*?GetThumbnailAsync\(TimeSpan\.FromMilliseconds\(100\)') {
    throw 'The review first frame must be extracted from the actual recording instead of relying on the MediaElement first paint.'
}
if ($code -notmatch 'VideoReviewPlayer_MediaOpened' -or $code -notmatch 'VideoReviewPoster\.Source\s*=\s*null') {
    throw 'The poster must remain until the recording player opens and be released when review closes.'
}

$liveCapture = $xaml.SelectSingleNode("//*[local-name()='CanvasControl' and @*[local-name()='Name']='VideoRecordingCanvas']")
if ($null -eq $liveCapture -or $xamlText -notmatch 'VideoPreviewStarting="VoiceButton_VideoPreviewStarting"' -or
    $xamlText -notmatch 'VideoPreviewStopping="VoiceButton_VideoPreviewStopping"') {
    throw 'The live video-note preview must be attached to the existing recording control lifecycle.'
}
if ($record -notmatch 'await button\.StartVideoPreviewAsync\(_recorder\.m_mediaCapture\)[\s\S]*?await _recorder\.StartAsync\(\)' -or
    $record -notmatch 'await _button\.StopVideoPreviewAsync\(recorder\.m_mediaCapture\)[\s\S]*?await recorder\.StopAsync\(\)') {
    throw 'Camera preview must start before video recording and stop before the owned MediaCapture is disposed.'
}
if ($videoNoteXaml -notmatch '<Grid x:Name="Presenter" CornerRadius="100" MaxWidth="200"\s*/>' -or
    $videoNoteXaml -match '<Grid\.Clip>' -or
    $videoNoteCode -notmatch 'OldSDK\.Background = null' -or
    $videoNoteCode -match 'VideoSurface\.Clip\s*=\s*new EllipseGeometry' -or
    $videoNoteCode -notmatch 'OldSDK\.Background\s*=\s*null;' -or
    $code -notmatch 'await e\.Capture\.StartPreviewAsync\(\)' -or
    $code -notmatch 'await e\.Capture\.StopPreviewAsync\(\)') {
    throw 'Live capture and sent video notes must use a transparent host and avoid unsupported XAML ellipse clipping.'
}
if ($code -notmatch 'record\.preview start failed[\s\S]*?e\.Complete\(\);' -or
    $xamlText -match 'OpacityMask|RadialGradientBrush') {
    throw 'Camera preview failure must be logged without blocking video-note recording or using XAML members absent from SDK 15063.'
}
if ($code -notmatch 'GetPreviewFrameAsync\(destination\)' -or
    $code -notmatch 'BitmapPixelFormat\.Bgra8' -or
    $code -match 'GetPreviewFrameAsync\(\)' -or
    $code -notmatch 'CanvasBitmap\.CreateFromSoftwareBitmap\(CanvasDevice\.GetSharedDevice\(\),\s*destinationBitmap\)' -or
    $code -notmatch 'Interval\s*=\s*TimeSpan\.FromMilliseconds\(100\)' -or
    $code -notmatch '_liveVideoPreviewFramePending' -or
    $code -notmatch 'UpdateLiveVideoPreviewAsync\(\)[\s\S]*?e\.Complete\(\);') {
    throw 'The preview must render the explicit BGRA target, avoid the unsupported parameterless frame path, and retain its bounded cadence/single-flight protection.'
}
if ($code -notmatch 'CanvasGeometry\.CreateCircle' -or
    $code -notmatch 'CreateLayer\(1,\s*circle\)' -or
    $code -notmatch 'record\.preview frame-presented') {
    throw 'The live camera frame must be rendered through the circular clip and traced after it reaches the on-screen canvas.'
}
if ($xamlText -notmatch '<canvas:CanvasControl x:Name="VideoRecordingCanvas" Width="208" Height="208" Draw="VideoRecordingCanvas_Draw"') {
    throw 'The live preview drawing surface must have an explicit phone-sized layout.'
}
if ($xamlText -notmatch 'x:Name="VideoRecordingPreviewFallback"' -or
    $code -notmatch 'RegisterLiveVideoPreviewFrameFailure' -or
    $code -notmatch '_liveVideoPreviewConsecutiveFailures\s*>=\s*5') {
    throw 'The user must see a camera-unavailable fallback only after repeated failed frame reads.'
}
if ($bubble -notmatch 'Media\.Margin = new Thickness\(0\)' -or $videoNoteXaml -notmatch 'HorizontalAlignment="Center"' -or $videoNoteXaml -match 'Background="\{ThemeResource MessageBackgroundBrush\}"') {
    throw 'The circular video-note surface must stay centered inside its message card without shifting the whole media block.'
}

Write-Output 'PASS: preview lifecycle and sharp review poster remain intact; sent-note circular media rendering still requires a separate fix.'
