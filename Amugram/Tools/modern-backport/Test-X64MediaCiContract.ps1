#requires -Version 7.2
param([string]$MediaDirectory)
$ErrorActionPreference = 'Stop'
function Require([bool]$Condition,[string]$Message) { if (!$Condition) { throw $Message } }
$producer = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'Build-X64NativeCiInputs.ps1') -Raw
$consumer = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'Invoke-AmugramCiBuild.ps1') -Raw
$provenance = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'Test-NativeInputProvenance.ps1') -Raw
$validator = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'Test-X64MediaInputs.ps1') -Raw
Require ($producer.Contains('AmugramX64MediaLibDir=$media')) 'Native producer must pass the media directory.'
Require ($producer.Contains('MediaManifestSha256')) 'Native producer must pin media manifest.'
Require ($consumer.Contains('AmugramX64MediaLibDir=')) 'CI must pass the pinned media directory.'
Require ($provenance.Contains('MediaManifestSha256') -and $provenance.Contains('Test-X64MediaInputs.ps1')) 'Provenance must verify media.'
foreach ($name in @('avcodec.lib','avformat.lib','avutil.lib','swscale.lib','swresample.lib','chromium-zlib.lib')) {
    Require ($validator.Contains("'$name'")) "Missing required media archive: $name"
}
if ($MediaDirectory) { & (Join-Path $PSScriptRoot 'Test-X64MediaInputs.ps1') -MediaDirectory $MediaDirectory }
'PASS: x64 media CI contract.'
