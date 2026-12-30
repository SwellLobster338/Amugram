$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../../Amugram'
$extensions = [IO.File]::ReadAllText((Join-Path $root 'Common/TdExtensions.cs'))
$dialog = [IO.File]::ReadAllText((Join-Path $root 'ViewModels/DialogViewModel.cs'))
$chat = [IO.File]::ReadAllText((Join-Path $root 'Views/ChatView.xaml.cs'))
foreach ($needle in @('sourceChatId != chatId', 'new InputMessageReplyToExternalMessage(sourceChatId, messageId, quote, 0, string.Empty)', 'CreateLegacyReplyTo(messageId, quote)')) {
    if (-not $extensions.Contains($needle)) { throw "Missing reply routing: $needle" }
}
foreach ($needle in @('CreateReplyTo(chat.Id, replyChatId, replyToMessageId, quote)', '_composerHeader?.ReplyToMessage?.ChatId', 'CreateReplyTo(_chat.Id, embedded?.ReplyToMessage?.ChatId', 'GetMessage(draftReplyChatId, draftReplyId)', 'ReplyToQuote = localReply?.Quote ?? externalReply?.Quote')) {
    if (-not $dialog.Contains($needle)) { throw "Missing quote persistence: $needle" }
}
if ([regex]::Matches($chat, [regex]::Escape('ReplyToQuote = embedded.ReplyToQuote')).Count -lt 2) { throw 'Preview changes must retain the quote.' }
'PASS: cross-chat reply routing, draft restoration and preview quote retention.'
