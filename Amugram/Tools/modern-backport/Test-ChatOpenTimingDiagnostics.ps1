param()

$repo = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$chatPage = Get-Content (Join-Path $repo 'Amugram/Views/ChatPage.xaml.cs') -Raw
$dialog = Get-Content (Join-Path $repo 'Amugram/ViewModels/DialogViewModel.cs') -Raw

if ($chatPage -notmatch '(?s)#if DEBUG \|\| AMUGRAM_DIAGNOSTICS.*?chat\.page\.xaml\.ms=.*?#endif') {
    throw 'ChatPage XAML constructor timing is missing or is not diagnostics-gated.'
}
if ($chatPage -notmatch 'chat\.page\.chatview\.ready\.totalMs=') {
    throw 'ChatView construction timing is missing.'
}
foreach ($stage in @('chat.nav.begin mode=', 'chat.nav.chatReady.ms=', 'chat.nav.openChatSent.ms=', 'chat.nav.hydrationReady.ms=')) {
    if ($dialog -notmatch [regex]::Escape($stage)) {
        throw "Chat navigation timing stage '$stage' is missing."
    }
}
if ($dialog -notmatch '(?s)#if DEBUG \|\| AMUGRAM_DIAGNOSTICS\s+var firstSliceStart = Items\.Count == 0.*?#else\s+const long firstSliceStart = 0L;\s+#endif') {
    throw 'First message history timing must compile away in ordinary Release builds.'
}
if ($dialog -notmatch 'chat\.firstSlice totalMs=[\s\S]*?messages=') {
    throw 'First history slice timing lacks duration or resulting item count.'
}

Write-Output 'PASS: diagnostics record ChatPage construction, navigation hydration, OpenChat dispatch, and first history slice timings; ordinary Release skips stopwatch capture.'
