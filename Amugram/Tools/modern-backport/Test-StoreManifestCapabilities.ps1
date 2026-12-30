#requires -Version 7.2
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'StoreManifestCapabilities.ps1')

[xml]$allowed = @'
<Package><Capabilities><Capability Name="internetClient"/><DeviceCapability Name="webcam"/></Capabilities></Package>
'@
Assert-StoreManifestCapabilities $allowed
$projectManifest = Join-Path $PSScriptRoot '../../Amugram/Package.appxmanifest'
Assert-StoreManifestCapabilities ([xml][IO.File]::ReadAllText((Resolve-Path $projectManifest)))

[xml]$restricted = @'
<Package><Capabilities><Capability Name="codeGeneration"/></Capabilities></Package>
'@
$rejected = $false
try { Assert-StoreManifestCapabilities $restricted }
catch { if ($_.Exception.Message -like '*codeGeneration*') { $rejected = $true } else { throw } }
if (!$rejected) { throw 'Store manifest validator accepted restricted codeGeneration capability.' }
'PASS: Store manifests reject codeGeneration and preserve ordinary declared capabilities.'
