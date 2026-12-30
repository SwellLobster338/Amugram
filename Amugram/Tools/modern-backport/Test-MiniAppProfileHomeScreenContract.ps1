$ErrorActionPreference = 'Stop'
$source = Get-Content -Raw (Join-Path $PSScriptRoot '..\..\Amugram\Views\ProfilePage.xaml.cs')
$start = $source.IndexOf('private async void MainMiniApp_Click(')
$end = $source.IndexOf('public void UpdateChat(', $start)
if ($start -lt 0 -or $end -lt 0) { throw 'Main Mini App handler not found' }
$handler = $source.Substring($start, $end - $start)
function Assert-Contract([string] $pattern, [string] $description) {
    if ($handler -notmatch $pattern) { throw "Missing contract: $description" }
}
Assert-Contract 'UserTypeBot bot\) \|\| !bot\.HasMainWebApp' 'confirmed main app bot'
Assert-Contract 'user\.GetActiveUsername\(\)' 'active bot username'
Assert-Contract 'new GetInternalLink\(\s*new InternalLinkTypeMainWebApp\(username, string\.Empty, new WebAppOpenModeFullSize\(\)\), false\)' 'TD-generated main app link'
Assert-Contract 'MiniAppHomeScreen\.IsCanonicalLink\(candidate\)' 'canonical link validation'
Assert-Contract 'canonicalLink = candidate\.AbsoluteUri' 'only generated link persisted'
Assert-Contract '(?s)await service\.SendAsync\(new GetInternalLink.*?if \(!IsCurrent\(\)\) return;.*?\["canonicalLink"\] = canonicalLink' 'navigation rechecked after link retrieval'
Assert-Contract 'ReferenceEquals\(origin, ViewModel\.NavigationService\.Content\)' 'navigation identity guard'
Write-Output 'Profile Mini App home screen source contract passed.'
