$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../../Amugram'
$chat = [IO.File]::ReadAllText((Resolve-Path (Join-Path $root 'Views/ChatView.xaml.cs')))
$banner = [IO.File]::ReadAllText((Resolve-Path (Join-Path $root 'Views/ChatView.xaml')))
$profile = [IO.File]::ReadAllText((Resolve-Path (Join-Path $root 'Views/ProfilePage.xaml.cs')))
if ($chat -notmatch 'CanManageVideoChats\s*==\s*true' -or $chat -notmatch 'if\s*\(!CanStartGroupCall\(chat\)\)\s*return' -or
    $chat -notmatch 'var canStart = CanStartGroupCall\(chat\)') { throw 'Group creation must check management rights.' }
if ($banner -notmatch 'GroupCallMicSlash' -or $chat -notmatch 'GroupCallMicSlash.Visibility\s*=' -or
    $chat -notmatch 'GroupCallMicIcon.Foreground\s*=') { throw 'Microphone state must have a distinct icon and color.' }
if ($profile -notmatch '_openedFromCurrentChat' -or $profile -notmatch 'LinkedChatId != 0') {
    throw 'Current-group navigation must be hidden while linked channel discussions remain reachable.'
}
Write-Output 'PASS: group banner, creation rights and profile navigation source contracts.'
