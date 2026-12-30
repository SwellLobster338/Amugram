$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../../Amugram'
$c = Get-Content (Join-Path $root 'Controls/Messages/Content/VoiceNoteContent.xaml.cs') -Raw
$x = Get-Content (Join-Path $root 'Controls/Messages/Content/VoiceNoteContent.xaml') -Raw
$m = Get-Content (Join-Path $root 'Views/ChatView.Modern.cs') -Raw
foreach ($fragment in @('ConditionalWeakTable<MessageViewModel, RecognitionState>', 'UpdateRecognition(voiceNote?.SpeechRecognitionResult)', 'SpeechRecognitionResultPending', 'SpeechRecognitionResultText', 'SpeechRecognitionResultError', 'state.Expanded = !state.Expanded')) {
 if (!$c.Contains($fragment)) { throw "Missing $fragment" }
}
if (!$m.Contains('new RecognizeSpeech(message.ChatId, message.Id)')) { throw 'Recognition request missing' }
if (!$x.Contains('Click="RecognitionToggle_Click"')) { throw 'Inline toggle missing' }
$doc = [xml]$x
Write-Output 'PASS: inline voice recognition source contract and XAML'
