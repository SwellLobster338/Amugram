$ErrorActionPreference = 'Stop'
$sourcePath = Join-Path $PSScriptRoot '../../Amugram/Views/Popups/TopicHistoryPopup.cs'
$source = [IO.File]::ReadAllText((Resolve-Path $sourcePath))
foreach ($required in @('public string Context { get; set; }','ContextVisibility = string.IsNullOrEmpty(context) ? Visibility.Collapsed : Visibility.Visible','CreateContextText(Service, message)','if (message.ForwardInfo != null)','service.GetTitle(message.ForwardInfo)','Additional.TopicHistoryForwardContext')) {
    if ($source -notmatch [regex]::Escape($required)) { throw "Forward context invariant missing: $required" }
}
if ($source -notmatch '<TextBlock Text=''\{Binding Context\}'' Visibility=''\{Binding ContextVisibility\}''') { throw 'Context label is not rendered as a compact optional row header.' }
$start = $source.IndexOf('private static string CreateContextText(')
$end = $source.IndexOf('private static string CreateReactionsSummary(', $start)
$helper = $source.Substring($start, $end - $start)
if ($helper -match 'ReplyToMessage|GetChat\(|GetUser\(|DownloadFile|Request\(') { throw 'Forward-only context must not infer unresolved replies or schedule API/download work.' }
if ($source -notmatch '_items\.ItemClick \+= async') { throw 'Topic History row tap-to-open regressed.' }
foreach ($lang in @('en','ru')) {
    $resource = [xml][IO.File]::ReadAllText((Join-Path $PSScriptRoot "../../Amugram/Strings/$lang/Additional.resw"))
    if (-not ($resource.root.data | Where-Object name -eq 'TopicHistoryForwardContext')) { throw "Forward context localization missing: $lang" }
}
if ($source -match '\bis not\b|\?\?=|\busing\s+var\b') { throw 'The change uses syntax newer than C# 7.3.' }
'PASS: Topic History shows a localized forward source only when TDLib resolves a title; hidden/unresolved replies are omitted, and media-row tap behavior remains unchanged.'
