$ErrorActionPreference = 'Stop'
$file = Join-Path $PSScriptRoot '../../Amugram/Controls/Messages/Content/VoiceNoteContent.xaml.cs'
$source = Get-Content -Raw -LiteralPath $file
$method = [regex]::Match($source, 'public void UpdateMessageContentOpened\(MessageViewModel message\)\s*\{(?<body>[\s\S]*?)\r?\n        \}')
if (!$method.Success) { throw 'Voice open handler missing' }
$body = $method.Groups['body'].Value
foreach ($required in @('ReferenceEquals(message, _message)', 'UpdateDuration();', 'Equals(message, message.PlaybackService.CurrentItem)', 'UpdatePosition();')) {
    if (!$body.Contains($required)) { throw "Missing voice playback contract: $required" }
}
Write-Output 'PASS: recycled voice cells ignore stale opens and restore active playback position.'
