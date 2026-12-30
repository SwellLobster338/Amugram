$ErrorActionPreference = 'Stop'
$path = Join-Path $PSScriptRoot '../../Amugram/Views/Popups/TopicHistoryPopup.cs'
$source = [IO.File]::ReadAllText((Resolve-Path $path))
$source = $source.Replace('            public string ReactionsSummary { get; set; }' + "`r`n", '')
$source = $source.Replace('            public Visibility ReactionsVisibility { get; set; }' + "`r`n", '')
$source = $source.Replace("<TextBlock Text='{Binding ReactionsSummary}' Visibility='{Binding ReactionsVisibility}' FontSize='12' Margin='0,4,0,0'/>", '')
$source = $source.Replace('                var reactions = CreateReactionsSummary(message.InteractionInfo);' + "`r`n", '')
$source = $source.Replace('ReactionsSummary = reactions, ReactionsVisibility = string.IsNullOrEmpty(reactions) ? Visibility.Collapsed : Visibility.Visible, ', '')
$start = $source.IndexOf('        private static string CreateReactionsSummary(')
if ($start -lt 0) { throw 'Reaction summary helper not found; source was not modified.' }
$next = $source.IndexOf('        private ImageSource GetCachedMediaThumbnail(', $start)
if ($next -lt 0) { throw 'Helper boundary not found; source was not modified.' }
$source = $source.Remove($start, $next - $start)
if ($source -match '\bReactionsSummary\b|\bReactionsVisibility\b|CreateReactionsSummary') { throw 'Rollback precondition failed; no write performed.' }
[IO.File]::WriteAllText((Resolve-Path $path), $source, [Text.UTF8Encoding]::new($true))
'Reaction summary rolled back; context, captions and thumbnails remain.'