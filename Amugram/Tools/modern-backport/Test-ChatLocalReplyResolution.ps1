$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$source = Get-Content -LiteralPath (Join-Path $root 'Amugram/ViewModels/DialogViewModel.cs') -Raw
$start = $source.IndexOf('private void ProcessReplies(Chat chat, IList<MessageViewModel> slice)')
$end = $source.IndexOf('public override async Task OnNavigatedToAsync(', $start)
if ($start -lt 0 -or $end -le $start) { throw 'Reply processing method not found.' }
$method = $source.Substring($start, $end - $start)
$checks = @(
    'replyId > 0',
    'message.ReplyInChatId == 0 || message.ReplyInChatId == message.ChatId',
    '!(message.Content is MessagePinMessage)',
    '!(message.Content is MessageGameScore)',
    '!(message.Content is MessagePaymentSuccessful)',
    'candidate.ChatId == chat.Id && candidate.Id > 0',
    'local.ChatId == message.ChatId',
    '!ReferenceEquals(local, message)',
    '_messageFactory.Create(this, local.Get())',
    'message.ReplyToMessageState = ReplyToMessageState.None',
    'new GetRepliedMessage(message.ChatId, message.Id)',
    'message.ReplyToMessageState = ReplyToMessageState.Deleted'
)
foreach ($check in $checks) {
    if (!$method.Contains($check)) { throw "Missing reply guard or fallback: $check" }
}
$local = $method.IndexOf('_messageFactory.Create(this, local.Get())')
$remote = $method.IndexOf('new GetRepliedMessage(message.ChatId, message.Id)')
if ($local -ge $remote -or $method.IndexOf('continue;', $local) -ge $remote) {
    throw 'Local resolution must finish before the remote fallback.'
}
Write-Output 'PASS: local same-chat reply guards and remote fallback are present.'
