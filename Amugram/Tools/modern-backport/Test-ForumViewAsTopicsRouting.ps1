$ErrorActionPreference = 'Stop'

$mainPath = Join-Path $PSScriptRoot '../../Amugram/Views/MainPage.xaml.cs'
$navigationPath = Join-Path $PSScriptRoot '../../Amugram/Common/TLNavigationService.cs'
$main = Get-Content -LiteralPath $mainPath -Raw
$navigation = Get-Content -LiteralPath $navigationPath -Raw

function Get-MethodBody([string]$Source, [string]$Signature) {
    $start = $Source.IndexOf($Signature, [StringComparison]::Ordinal)
    if ($start -lt 0) { throw "Method was not found: $Signature" }
    $open = $Source.IndexOf('{', $start)
    if ($open -lt 0) { throw "Method body was not found: $Signature" }
    $depth = 0
    for ($i = $open; $i -lt $Source.Length; $i++) {
        if ($Source[$i] -eq '{') { $depth++ }
        elseif ($Source[$i] -eq '}') {
            $depth--
            if ($depth -eq 0) { return $Source.Substring($open, $i - $open + 1) }
        }
    }
    throw "Method body is unterminated: $Signature"
}

$mainNavigate = Get-MethodBody $main 'public async void Navigate(object item)'
if (-not $mainNavigate.Contains('if (chat.ViewAsTopics)') -or
    $mainNavigate.Contains('SendAsync(new GetSupergroup(super.SupergroupId))')) {
    throw 'The main chat/search route must use Chat.ViewAsTopics without waiting on uncached supergroup metadata.'
}

$navigateToChat = Get-MethodBody $navigation 'public async void NavigateToChat(Chat chat,'
if (-not $navigateToChat.Contains('chat.Type is ChatTypeSupergroup && chat.ViewAsTopics') -or
    -not $navigateToChat.Contains('message == null && thread == null && !scheduled') -or
    -not $navigateToChat.Contains('Navigate(typeof(ForumTopicsPage), chat.Id, state)')) {
    throw 'Shared chat routes must open the topics page only for an unaddressed forum in topics mode.'
}
if ($navigateToChat -notmatch 'message == null && thread == null && !scheduled') {
    throw 'Message/thread/scheduled navigation must retain its explicit target.'
}

Write-Output 'PASS: forum navigation honors Chat.ViewAsTopics and preserves explicit message, thread and scheduled destinations.'
