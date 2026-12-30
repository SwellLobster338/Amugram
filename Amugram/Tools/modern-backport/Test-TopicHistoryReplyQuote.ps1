$ErrorActionPreference = 'Stop'
$path = Join-Path $PSScriptRoot '../../Amugram/Views/Popups/TopicHistoryPopup.cs'
$source = [IO.File]::ReadAllText((Resolve-Path $path))
foreach ($required in @('MessageReplyToMessage)?.Quote?.Text','Additional.TopicHistoryReplyQuote','quote.Length > 160','ReplyQuoteVisibility','ReplyQuote = replyQuote','MaxLines=''2''','TextTrimming=''CharacterEllipsis''','_items.ItemClick += async')) {
    if ($source -notmatch [regex]::Escape($required)) { throw "Reply quote preview invariant missing: $required" }
}
$start = $source.IndexOf('private static string CreateReplyQuote(')
$end = $source.IndexOf('private ImageSource GetCachedMediaThumbnail(', $start)
if($start -lt 0 -or $end -lt $start){throw 'Reply quote helper boundaries missing'}
$helper=$source.Substring($start,$end-$start)
if($helper -match 'Request\(|LoadAsync\(|GetMessage|DownloadFile|message\.ReplyToMessage') { throw 'Reply quote preview must only use the already-loaded reply quote.' }
foreach($lang in @('en','ru')){$res=[xml][IO.File]::ReadAllText((Join-Path $PSScriptRoot "../../Amugram/Strings/$lang/Additional.resw"));if(-not($res.root.data|Where-Object name -eq 'TopicHistoryReplyQuote')){throw "Localized quote label missing: $lang"}}
if ($source -match '\bis not\b|\?\?=|\busing\s+var\b') { throw 'The change uses syntax newer than C# 7.3.' }
'PASS: Topic History renders only bounded text quotes already present in MessageReplyToMessage; no replied-message fetch.'