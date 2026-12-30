$ErrorActionPreference = 'Stop'
$source = Get-Content -Raw (Join-Path $PSScriptRoot '../../Amugram/Views/Popups/TopicHistoryPopup.cs')
foreach ($fragment in @('ReplyCommand', 'ReplyVisibility', '_replyTarget = message', 'CreateLegacyReplyTo(_replyTarget.Id)', 'new SendMessage(chatId, topicId, reply', 'replyBar.Visibility = Visibility.Collapsed')) {
    if (-not $source.Contains($fragment)) { throw "Missing reply behavior: $fragment" }
}
foreach ($fragment in @('ReactionTypeCustomEmoji', 'TextEntityTypeCustomEmoji', 'SameReaction(x.Type, type)', 'ReactionText(reaction.Type')) {
    if (-not $source.Contains($fragment)) { throw "Missing custom reaction behavior: $fragment" }
}
Write-Output 'Topic history reply and reaction source checks passed.'
