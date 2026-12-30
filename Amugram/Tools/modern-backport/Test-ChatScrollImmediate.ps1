$ErrorActionPreference = 'Stop'
$source = [IO.File]::ReadAllText((Resolve-Path (Join-Path $PSScriptRoot '../../Amugram/Controls/Chats/ChatListView.cs')))
if ($source -notmatch 'public void ScrollToBottom\(\)[\s\S]*?ScrollingHost\.ChangeView\(null, ScrollingHost\.ScrollableHeight, null, true\)') {
    throw 'The chat down button must scroll to the current bottom without waiting for an animation.'
}
'PASS: chat bottom scrolling disables the scroll animation.'
