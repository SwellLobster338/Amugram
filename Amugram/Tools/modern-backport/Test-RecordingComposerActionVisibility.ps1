$ErrorActionPreference = 'Stop'

$root = Resolve-Path (Join-Path $PSScriptRoot '..\..\Amugram')
$chat = Get-Content -LiteralPath (Join-Path $root 'Views\ChatView.xaml.cs') -Raw

$started = [regex]::Match($chat, 'private void VoiceButton_RecordingStarted\(object sender, EventArgs e\)(?<body>[\s\S]*?)\n        }').Groups['body'].Value
$stopped = [regex]::Match($chat, 'private void VoiceButton_RecordingStopped\(object sender, EventArgs e\)(?<body>[\s\S]*?)\n        }').Groups['body'].Value
$completed = [regex]::Match($chat, 'private void VoiceButton_RecordingSendCompleted\(object sender, EventArgs e\)(?<body>[\s\S]*?)\n        }').Groups['body'].Value

if (-not $started.Contains('_attachVisibilityBeforeRecording = btnAttach.Visibility;') -or
    -not $started.Contains('btnAttach.Visibility = Visibility.Collapsed;') -or
    -not $started.Contains('ButtonStickers.Visibility = Visibility.Collapsed;')) {
    throw 'The paperclip and emoji/sticker action must be hidden when recording starts, after saving their previous visibility.'
}
if (-not $stopped.Contains('btnAttach.Visibility = _attachVisibilityBeforeRecording;') -or
    -not $stopped.Contains('ButtonStickers.Visibility = _stickerVisibilityBeforeRecording;')) {
    throw 'The normal composer actions must return after a normal stop/cancel animation.'
}
if (-not $completed.Contains('btnAttach.Visibility = _attachVisibilityBeforeRecording;') -or
    -not $completed.Contains('ButtonStickers.Visibility = _stickerVisibilityBeforeRecording;')) {
    throw 'The terminal recording callback must restore the normal composer after an interrupted animation or failure.'
}

'PASS: paperclip and emoji/sticker action hide during capture and restore their saved visibility on every terminal recording path.'
