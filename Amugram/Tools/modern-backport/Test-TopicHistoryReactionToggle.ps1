$ErrorActionPreference = 'Stop'
$path = Join-Path $PSScriptRoot '../../Amugram/Views/Popups/TopicHistoryPopup.cs'
$source = [IO.File]::ReadAllText((Resolve-Path $path))
foreach ($required in @(
    'Command = new RelayCommand(() => ToggleReaction(message, reaction.Type, reaction.IsChosen))',
    'private void ToggleReaction(Message message, ReactionType type, bool isChosen)',
    'private async void ToggleReactionAsync(Message message, ReactionType type, bool isChosen)',
    'if (message == null || !(type is ReactionTypeEmoji requestedEmoji) || IsClosed || !BelongsToChat(message)) return;',
    '_messages.FirstOrDefault(x => x.Id == message.Id && BelongsToChat(x))',
    'current.InteractionInfo?.Reactions?.Reactions?.FirstOrDefault',
    'string.Equals(emoji.Emoji, requestedEmoji.Emoji, StringComparison.Ordinal)',
    'if (loadedReaction.IsChosen != isChosen)',
    'if (current == null || !_reactionRequests.Add(current.Id)) return;',
    'await Service.SendAsync(new RemoveMessageReaction(current.ChatId, current.Id, loadedReaction.Type))',
    'await Service.SendAsync(new AddMessageReaction(current.ChatId, current.Id, loadedReaction.Type, false, true))',
    'generation == _generation && response is Error error',
    'finally { _reactionRequests.Remove(current.Id); }',
    "Command='{Binding Command}'",
    '_items.ItemClick += async (s, e) => await OpenMessageAsync'
)) {
    if ($source -notmatch [regex]::Escape($required)) { throw "Reaction toggle invariant missing: $required" }
}
$start = $source.IndexOf('private async void ToggleReactionAsync(Message message, ReactionType type, bool isChosen)')
$end = $source.IndexOf('private static string CreateReplyQuote(', $start)
if ($start -lt 0 -or $end -lt $start) { throw 'Reaction handler boundaries missing.' }
$handler = $source.Substring($start, $end - $start)
if ($handler -match 'Service\.Send\(') { throw 'Reaction request must be awaited and surface TDLib errors.' }
if ($handler -match 'new (Add|Remove)MessageReaction' -and $handler -notmatch 'await Service\.SendAsync') { throw 'Reaction request is not gated by the awaited tap handler.' }
if ($source -match '\bis not\b|\?\?=|\busing\s+var\b') { throw 'The change uses syntax newer than C# 7.3.' }
'PASS: reaction requests are sent only by the explicit button command, from the current loaded chat/topic message and current loaded emoji state; stale, duplicate, unavailable, closed, and error paths are guarded, with row tap-to-open preserved.'
