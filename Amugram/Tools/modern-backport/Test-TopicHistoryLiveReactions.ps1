$ErrorActionPreference = 'Stop'
$path = Join-Path $PSScriptRoot '../../Amugram/Views/Popups/TopicHistoryPopup.cs'
$source = [IO.File]::ReadAllText((Resolve-Path $path))
foreach ($required in @('IHandle<UpdateMessageInteractionInfo>','public void Handle(UpdateMessageInteractionInfo update)','update.ChatId != (_direct?.ChatId ?? _subscriberChat?.Id)','x.Id == update.MessageId && BelongsToChat(x)','message.InteractionInfo = update.InteractionInfo','UpdateHistory(() =>')) {
    if ($source -notmatch [regex]::Escape($required)) { throw "Live reaction update invariant missing: $required" }
}
$handlerStart = $source.IndexOf('public void Handle(UpdateMessageInteractionInfo update)')
$handlerEnd = $source.IndexOf('public void Handle(UpdateDeleteMessages update)', $handlerStart)
$handler = $source.Substring($handlerStart, $handlerEnd - $handlerStart)
$dispatchIndex = $handler.IndexOf('UpdateHistoryIf(() =>', [StringComparison]::Ordinal)
$lookupIndex = $handler.IndexOf('_messages.FirstOrDefault', [StringComparison]::Ordinal)
$mutationIndex = $handler.IndexOf('message.InteractionInfo = update.InteractionInfo', [StringComparison]::Ordinal)
if ($dispatchIndex -lt 0 -or $dispatchIndex -gt $lookupIndex -or $lookupIndex -gt $mutationIndex) {
    throw 'Cached collection lookup and mutation must both run inside the dispatched UI action.'
}
$conditionalStart = $source.IndexOf('private async void UpdateHistoryIf(System.Func<bool> change)')
$conditionalEnd = $source.IndexOf('public void Handle(UpdateNewMessage update)', $conditionalStart)
$conditional = $source.Substring($conditionalStart, $conditionalEnd - $conditionalStart)
if ($conditional -notmatch 'change\(\)\) Render\(\)' -or $conditional -match 'change\(\); Render\(\)') {
    throw 'Unmatched updates must not rerender; matched updates must render after the dispatched change.'
}
if ($handler -match 'Request\(|LoadAsync\(|GetMessage|DownloadFile') { throw 'Interaction update must use only the cached topic message.' }
if ($source -notmatch '_aggregator\?\.Subscribe\(this\)' -or $source -notmatch '_aggregator\?\.Unsubscribe\(this\)') { throw 'Event subscription lifecycle missing.' }
if ($source -match '\bis not\b|\?\?=|\busing\s+var\b') { throw 'The change uses syntax newer than C# 7.3.' }
'PASS: current-chat/current-topic cached message interaction updates rerender live without fetches.'
