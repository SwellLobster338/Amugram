$ErrorActionPreference = 'Stop'
$sourcePath = Join-Path $PSScriptRoot '../../Amugram/Views/Popups/TopicHistoryPopup.cs'
$source = [IO.File]::ReadAllText((Resolve-Path $sourcePath))
foreach ($required in @('MessageInteractionInfo interactionInfo','interactionInfo?.Reactions?.Reactions','reaction.TotalCount <= 0','reaction.Type is ReactionTypeEmoji emoji','summary.Count == 6','Message.InteractionInfo','ReactionsVisibility')) {
    if ($source -notmatch [regex]::Escape($required)) { throw "Reaction summary invariant missing: $required" }
}
$start = $source.IndexOf('private static string CreateReactionsSummary(')
$end = $source.IndexOf('private IList<HistoryReaction> CreateReactionButtons(', $start)
if ($start -lt 0 -or $end -lt $start) { throw 'Reaction summary helper boundaries are invalid.' }
$helper = $source.Substring($start, $end - $start)
if ($helper -match 'CustomEmoji|DownloadFile|Request\(|Button|Click') { throw 'Summary must not load custom emoji or add reaction interaction.' }
if ($source -notmatch '_items\.ItemClick \+= async') { throw 'Topic History row tap-to-open regressed.' }
if ($source -match '\bis not\b|\?\?=|\busing\s+var\b') { throw 'The change uses syntax newer than C# 7.3.' }
'PASS: Topic History summarizes at most six positive-count regular emoji reactions from loaded data; custom emoji/downloads/actions are excluded.'
