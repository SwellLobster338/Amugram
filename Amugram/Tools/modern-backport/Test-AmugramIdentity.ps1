$ErrorActionPreference='Stop'
$root=Resolve-Path (Join-Path $PSScriptRoot '../..')
$fixture=Join-Path $root '_chat_archives/phase24.17-manifest-test'
New-Item -ItemType Directory -Path $fixture -Force | Out-Null
foreach($configuration in @('Debug','Release')){
 Copy-Item -LiteralPath (Join-Path $root 'Amugram/Package.appxmanifest') -Destination (Join-Path $fixture 'Package.appxmanifest') -Force
 & (Join-Path $root 'UpdateManifest.ps1') -path $fixture -config $configuration | Out-Null
 [xml]$manifest=[IO.File]::ReadAllText((Join-Path $fixture 'Package.appxmanifest'))
 if($manifest.Package.Identity.Name -ne 'SwellLobster338.Amugram'){throw "Build script restored old identity in $configuration"}
 if($manifest.Package.Identity.Publisher -ne 'CN=4F72C39A-75BB-430D-AFB6-5D3D3BCA4C02'){throw "Build script restored wrong Store publisher in $configuration"}
 $phone=$manifest.GetElementsByTagName('mp:PhoneIdentity')[0]
 if($phone.PhoneProductId -ne '3285f344-8f33-43fa-bd20-3a093548f6d0'){throw 'Separate phone identity lost'}
}
[xml]$store=[IO.File]::ReadAllText((Join-Path $root 'Amugram/Package.StoreAssociation.xml'))
if($store.GetElementsByTagName('MainPackageIdentityName')[0].InnerText -ne 'SwellLobster338.Amugram'){throw 'Old Store association identity'}
if($store.GetElementsByTagName('Publisher')[0].InnerText -ne 'CN=4F72C39A-75BB-430D-AFB6-5D3D3BCA4C02'){throw 'Store association publisher does not match Partner Center identity'}
Write-Output 'PASS: Debug/Release manifest and Store association use Partner Center identity; PhoneProductId remains separate.'
