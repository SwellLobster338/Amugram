$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'Test-StoreBundleIdentity.ps1')
$publisher = 'CN=4F72C39A-75BB-430D-AFB6-5D3D3BCA4C02'
[xml]$bundle = "<Bundle><Identity Name='SwellLobster338.Amugram' Publisher='$publisher' Version='26.12.6229.129'/></Bundle>"
[xml]$app = "<Package><Identity Name='SwellLobster338.Amugram' Publisher='$publisher' Version='26.12.6229.129' ProcessorArchitecture='arm'/></Package>"
Assert-StoreBundleIdentity $bundle $app ARM
foreach ($attribute in @('Name','Publisher','Version','ProcessorArchitecture')) {
    $changed = $app.Clone()
    $changed.Package.Identity.SetAttribute($attribute, 'invalid')
    $rejected = $false
    try { Assert-StoreBundleIdentity $bundle $changed ARM } catch { $rejected = $true }
    if (!$rejected) { throw "Accepted invalid $attribute" }
}
'PASS: Store bundle identity, version and architecture contract.'
