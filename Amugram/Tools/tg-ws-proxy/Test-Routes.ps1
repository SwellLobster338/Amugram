$ErrorActionPreference='Stop'
$source=[IO.File]::ReadAllText("$PSScriptRoot\upstream\config.py")
$encoded=[regex]::Match($source,'(?s)_CFPROXY_ENC:[^\r\n]*=\s*\[(.*?)\]').Groups[1].Value
$expected=[regex]::Matches($encoded,"'([a-z]+)\.com'") | ForEach-Object {
 $name=$_.Groups[1].Value; $size=$name.Length
 -join @($name.ToCharArray() | ForEach-Object {[char](([int]$_-97-$size+26)%26+97)}) + '.co.uk'
} | Select-Object -Unique
$routes=[IO.File]::ReadAllText("$PSScriptRoot\..\..\Amugram\Services\TgWsRoutes.cs")
$actual=[regex]::Matches($routes,'"([a-z]+\.co\.uk)"') | ForEach-Object {$_.Groups[1].Value}
if(($actual -join ',') -ne ($expected -join ',')){throw 'Fallback domains differ from official pinned Flowseal list'}
if($routes -notmatch 'if \(!protocol.Test\)'){throw 'Production CF enabled for test DC'}
"PASS: all $($actual.Count) CF domains exactly match pinned Flowseal defaults; no custom endpoints."

