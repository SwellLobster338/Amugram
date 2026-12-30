$ErrorActionPreference = 'Stop'
$path = Join-Path $PSScriptRoot '../../Amugram/Views/Popups/TopicHistoryPopup.cs'
$source = [IO.File]::ReadAllText((Resolve-Path $path))
$source = $source.Replace('            public string ReplyQuote { get; set; }' + "`r`n", '')
$source = $source.Replace('            public Visibility ReplyQuoteVisibility { get; set; }' + "`r`n", '')
$source = $source.Replace("<TextBlock Text='{Binding ReplyQuote}' Visibility='{Binding ReplyQuoteVisibility}' TextWrapping='WrapWholeWords' MaxLines='2' FontSize='12' Opacity='0.75' TextTrimming='CharacterEllipsis' Margin='0,4,0,0'/>", '')
$source = $source.Replace('                var replyQuote = CreateReplyQuote(message);' + "`r`n", '')
$source = $source.Replace('ReplyQuote = replyQuote, ReplyQuoteVisibility = string.IsNullOrEmpty(replyQuote) ? Visibility.Collapsed : Visibility.Visible, ', '')
$start = $source.IndexOf('        private static string CreateReplyQuote(')
if ($start -lt 0) { throw 'Reply quote helper not found; source was not modified.' }
$next = $source.IndexOf('        private ImageSource GetCachedMediaThumbnail(', $start)
if ($next -lt 0) { throw 'Helper boundary missing; source was not modified.' }
$source = $source.Remove($start, $next - $start)
if ($source -match 'ReplyQuote|CreateReplyQuote') { throw 'Rollback postcondition failed; no write performed.' }
[IO.File]::WriteAllText((Resolve-Path $path), $source, [Text.UTF8Encoding]::new($true))
foreach($lang in @('en','ru')){$resourcePath=Join-Path $PSScriptRoot ("../../Amugram/Strings/{0}/Additional.resw" -f $lang);$resource=[IO.File]::ReadAllText((Resolve-Path $resourcePath));$resource=[regex]::Replace($resource,'\s*<data name="TopicHistoryReplyQuote".*?</data>','');[IO.File]::WriteAllText((Resolve-Path $resourcePath),$resource,[Text.UTF8Encoding]::new($true))}
'Reply quote preview rolled back; previous Topic History features remain.'