$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../../Amugram'
$c = Get-Content (Join-Path $root 'Controls/Messages/Content/VideoNoteContent.xaml.cs') -Raw
$x = Get-Content (Join-Path $root 'Controls/Messages/Content/VideoNoteContent.xaml') -Raw
$m = Get-Content (Join-Path $root 'Views/ChatView.Modern.cs') -Raw
foreach ($fragment in @('ConditionalWeakTable<MessageViewModel, RecognitionState>', 'UpdateRecognition(videoNote?.SpeechRecognitionResult)', 'SpeechRecognitionResultPending', 'SpeechRecognitionResultText', 'SpeechRecognitionResultError', 'VideoSurface.Constraint = message;', 'state.Expanded = !state.Expanded')) {
 if (!$c.Contains($fragment)) { throw "Missing $fragment" }
}
if (!$m.Contains('message.Content is MessageVideoNote')) { throw 'Video recognition action missing' }
if (!$x.Contains('Click="RecognitionToggle_Click"')) { throw 'Inline toggle missing' }
$doc = [xml]$x
Write-Output 'PASS: inline video recognition source contract and XAML'
