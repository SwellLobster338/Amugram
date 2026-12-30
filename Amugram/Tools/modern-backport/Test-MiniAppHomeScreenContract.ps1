$ErrorActionPreference = 'Stop'
$source = Get-Content -Raw (Join-Path $PSScriptRoot '..\..\Amugram\Common\MiniAppHomeScreen.cs')
function Assert-Source([string] $pattern, [string] $description) {
    if ($source -notmatch $pattern) { throw "Missing contract: $description" }
}
Assert-Source 'link\.Scheme == "https".*' 'HTTPS only'
Assert-Source 'link\.Host\.Equals\("t\.me", StringComparison\.OrdinalIgnoreCase\)' 'Telegram host only'
Assert-Source 'link\.IsDefaultPort.*string\.IsNullOrEmpty\(link\.UserInfo\)' 'no custom port or credentials'
Assert-Source 'string\.IsNullOrEmpty\(link\.Fragment\)' 'no fragment'
Assert-Source 'GetInternalLinkType\(link\.AbsoluteUri\)' 'TDLib link classification'
Assert-Source 'SearchPublicChat\(username\)' 'resolve bot identity'
Assert-Source 'user\?\.Id == botId && user\.Type is UserTypeBot' 'same bot required'
Assert-Source 'GestureLifetime = TimeSpan\.FromSeconds\(10\)' 'bounded trusted gesture'
Assert-Source '(?s)if \(!Fresh\(gesture\).*?IsVerifiedAsync\(service, botId, canonicalLink, isCurrent\).*?!Fresh\(gesture\)' 'recheck gesture after resolution'
Assert-Source 'new SecondaryTile\(id, name, id,' 'opaque tile activation argument'
Assert-Source 'await tile\.RequestCreateAsync\(\)' 'system confirmation'
Assert-Source 'TileId\(s, b, uri\) != id' 'validate stored activation identity'
Assert-Source 'launch\.Arguments != id' 'reject mismatched activation'
Assert-Source 'VerifyActivationAsync' 'revalidate bot on activation'
Write-Output 'Mini App home screen source contract passed.'
