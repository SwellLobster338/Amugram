#requires -Version 7.2
$ErrorActionPreference = 'Stop'
$source = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Services/NotificationsService.cs') -Raw
foreach ($required in @(
    'caption = BoundToastText(caption, 128);',
    'message = BoundToastText(message, 384);',
    'IsToastPayloadError(error)',
    'The size of the notification content is too large.',
    '(c >= 0x20 && c <= 0xD7FF)',
    '(c >= 0xE000 && c <= 0xFFFD)',
    'char.IsHighSurrogate(c)',
    'caption.Replace("]]>", "]]]]><![CDATA[>")',
    'message.Replace("]]>", "]]]]><![CDATA[>")',
    'Notification delivery is best effort.'
)) {
    if (!$source.Contains($required)) { throw "Missing payload safeguard: $required" }
}
Write-Output 'PASS: notification payload bounds and failure containment source contract.'
