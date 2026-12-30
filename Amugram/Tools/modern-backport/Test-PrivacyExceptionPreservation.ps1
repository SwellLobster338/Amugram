$ErrorActionPreference = 'Stop'
$s = Get-Content -Raw (Join-Path $PSScriptRoot '../../Amugram/ViewModels/Settings/Privacy/SettingsPrivacyViewModelBase.cs')
foreach ($fragment in @('AppendExistingUserChatsAsync(_allowedUsers.UserIds, chats)', 'AppendExistingUserChatsAsync(_restrictedUsers.UserIds, chats)', 'if (!await AppendExistingUserChatsAsync', 'response is Chat chat', 'response is Error error ? error.Message', 'return false;')) {
    if (!$s.Contains($fragment)) { throw "Missing privacy exception preservation $fragment" }
}
Write-Output 'Privacy exception preservation checks passed'
