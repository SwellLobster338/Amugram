$ErrorActionPreference = 'Stop'
$s = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Views/Popups/StoryManagementPopup.cs') -Raw
foreach ($pattern in @('StoryPrivacySettingsSelectedUsers\)\?\.UserIds','SharePopup\.PickChatsAsync','if \(chats == null\) return','new StoryPrivacySettingsSelectedUsers\(ids\)')) {
    if ($s -notmatch $pattern) { throw "Missing $pattern" }
}
Write-Output 'PASS: story privacy selection'
