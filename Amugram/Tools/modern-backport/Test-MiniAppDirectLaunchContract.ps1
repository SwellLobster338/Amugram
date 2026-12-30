$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '..\..\Amugram'
$message = Get-Content -Raw (Join-Path $root 'Common\MessageHelper.cs')
$profile = Get-Content -Raw (Join-Path $root 'Views\ProfilePage.xaml.cs')
$start = $message.IndexOf('private static async Task<bool> TryOpenMiniAppLinkAsync(')
$end = $message.IndexOf('// Folder invite preview', $start)
if ($start -lt 0 -or $end -lt 0) { throw 'Mini App link handler not found' }
$handler = $message.Substring($start, $end - $start)
function Assert-Contract([string] $source, [string] $pattern, [string] $description) {
    if ($source -notmatch $pattern) { throw "Missing contract: $description" }
}
Assert-Contract $handler '(?s)InternalLinkTypeMainWebApp.*?InternalLinkTypeWebApp.*?recognized = true' 'recognize both app link types'
Assert-Contract $handler '(?s)catch \(Exception\).*?if \(recognized.*?return recognized;' 'no generic fallback after recognition'
Assert-Contract $handler 'string\.IsNullOrEmpty\(uri\.UserInfo\)' 'reject link credentials'
Assert-Contract $handler 'string\.IsNullOrEmpty\(opened\.UserInfo\)' 'reject authorized URL credentials'
Assert-Contract $handler '(?s)SearchPublicChat.*?ReferenceEquals\(origin, navigation\.Content\).*?GetMainWebApp.*?GetWebAppLinkUrl.*?ReferenceEquals\(origin, navigation\.Content\)' 'resolve and navigate only while current'
Assert-Contract $handler '\["canonicalLink"\] = MiniAppHomeScreen\.IsCanonicalLink\(uri\)' 'original link for home screen'
Assert-Contract $profile '(?s)GetMainWebApp.*?uri\.Scheme == "https" && string\.IsNullOrEmpty\(uri\.UserInfo\)' 'profile URL validation'
Write-Output 'Direct Mini App launch source contract passed.'
