$ErrorActionPreference = 'Stop'

$forumPath = Join-Path $PSScriptRoot '../../Amugram/Views/ForumTopicsPage.xaml.cs'
$dialogPath = Join-Path $PSScriptRoot '../../Amugram/ViewModels/DialogViewModel.cs'
$forum = Get-Content -LiteralPath $forumPath -Raw
$dialog = Get-Content -LiteralPath $dialogPath -Raw

function Get-MethodBody([string]$Text, [string]$Signature) {
    $start = $Text.IndexOf($Signature, [StringComparison]::Ordinal)
    if ($start -lt 0) { throw "Method was not found: $Signature" }
    $open = $Text.IndexOf('{', $start)
    $depth = 0
    for ($i = $open; $i -lt $Text.Length; $i++) {
        if ($Text[$i] -eq '{') { $depth++ }
        elseif ($Text[$i] -eq '}') {
            $depth--
            if ($depth -eq 0) { return $Text.Substring($open, $i - $open + 1) }
        }
    }
    throw "Method body is unterminated: $Signature"
}

$click = Get-MethodBody $forum 'private void TopicsList_ItemClick('
foreach ($required in @('["forum_topic"] = item.Topic', 'state["forum_chat"] = chat', 'Navigate(typeof(ChatThreadPage), $"{_chatId};{item.MessageThreadId}", state)')) {
    if (-not $click.Contains($required)) { throw "The topic route must carry its already-loaded context: $required" }
}

$onNavigated = Get-MethodBody $dialog 'public override async Task OnNavigatedToAsync(object parameter, NavigationMode mode, IDictionary<string, object> state)'
$takeTopic = $onNavigated.IndexOf('state.TryGet("forum_topic", out preloadedForumTopic)', [StringComparison]::Ordinal)
$useTopic = $onNavigated.IndexOf('hasPreloadedForumTopic', [StringComparison]::Ordinal)
$getSupergroup = $onNavigated.IndexOf('await ProtoService.SendAsync(new GetSupergroup', [StringComparison]::Ordinal)
$getTopic = $onNavigated.IndexOf('await ProtoService.SendAsync(new GetForumTopic', [StringComparison]::Ordinal)
$setChat = $onNavigated.IndexOf('Chat = chat;', [StringComparison]::Ordinal)
if ($takeTopic -lt 0 -or $useTopic -lt $takeTopic -or $setChat -lt $useTopic) {
    throw 'The supplied topic/chat context must be consumed and applied before ChatView hydrates its header.'
}
if ($getSupergroup -lt 0 -or $getTopic -lt 0 -or $getSupergroup -lt $useTopic -or $getTopic -lt $useTopic) {
    throw 'Fallback metadata requests must remain available for deep links without supplied forum context.'
}

Write-Output 'PASS: forum row carries its loaded Chat/ForumTopic; ChatThreadPage applies matching topic state before header hydration and retains metadata fallbacks for deep links.'
