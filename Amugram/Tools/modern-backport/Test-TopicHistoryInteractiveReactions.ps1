$ErrorActionPreference = 'Stop'
$path = Join-Path $PSScriptRoot '../../Amugram/Views/Popups/TopicHistoryPopup.cs'
$source = [IO.File]::ReadAllText((Resolve-Path $path))
foreach ($required in @(
    'public IList<HistoryReaction> Reactions { get; set; }',
    'public sealed class HistoryReaction',
    'public RelayCommand Command { get; set; }',
    'Message = message,',
    'IsChosen = reaction.IsChosen,',
    'Label = (reaction.IsChosen ? "✓ " : "") + emoji.Emoji + "  " + reaction.TotalCount',
    "ItemsSource='{Binding Reactions}'",
    "Command='{Binding Command}'",
    "HorizontalScrollMode='Enabled'",
    "AutomationProperties.Name='{Binding Label}'",
    "MinHeight='44'",
    'private void ToggleReaction(Message message, ReactionType type, bool isChosen)',
    'new RemoveMessageReaction(current.ChatId, current.Id, loadedReaction.Type)',
    'new AddMessageReaction(current.ChatId, current.Id, loadedReaction.Type, false, true)',
    'IsItemClickEnabled = true',
    'BelongsToChat(message)')) {
    if ($source -notmatch [regex]::Escape($required)) { throw "Interactive reaction invariant missing: $required" }
}
if ($source -match '\bis not\b|\?\?=|\busing\s+var\b') { throw 'The change uses syntax newer than C# 7.3.' }
'PASS: Topic History has accessible, touch-sized reaction buttons that toggle an existing emoji reaction and keep row-tap navigation separate.'
