#requires -Version 5.1
param([Parameter(Mandatory)][string]$Manifest)
$ErrorActionPreference = 'Stop'
$bytes = [IO.File]::ReadAllBytes($Manifest)
$text = [Text.Encoding]::UTF8.GetString($bytes)
$xml = [xml]$text.TrimStart([char]0xfeff)
if ($xml.Package.Identity.Name -ne 'SwellLobster338.Amugram' -or
    $xml.Package.Identity.Publisher -ne 'CN=4F72C39A-75BB-430D-AFB6-5D3D3BCA4C02') {
    throw 'Unexpected manifest identity after UpdateManifest.'
}
$pattern = '(<Identity\s[^>]*?Publisher=")[^"]+(")'
if ([regex]::Matches($text,$pattern).Count -ne 1) { throw 'Unexpected Identity serialization.' }
$result = [regex]::Replace($text,$pattern,{ param($m) $m.Groups[1].Value + 'CN=SwellLobster338' + $m.Groups[2].Value })
[IO.File]::WriteAllText($Manifest,$result,[Text.UTF8Encoding]::new($false))
