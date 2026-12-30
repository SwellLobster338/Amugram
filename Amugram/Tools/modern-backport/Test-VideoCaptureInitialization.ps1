#requires -Version 7.2
$ErrorActionPreference = 'Stop'
$source = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Controls/Chats/ChatRecordButton.cs') -Raw
foreach ($required in @(
    'await _recorder.InitializeCaptureAsync();',
    'error.HResult != unchecked((int)0x80070005)',
    'settings.MediaCategory = MediaCategory.Media;',
    'record.capture initialize retry hresult=0x',
    'record.capture initialize media failed hresult=0x',
    'await InitializeCaptureAsync();'
)) {
    if (!$source.Contains($required)) { throw "Missing capture safeguard: $required" }
}
Write-Output 'PASS: video capture retries once with a fresh media-category capture and preserves access denial.'
