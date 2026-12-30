#requires -Version 7.2
[CmdletBinding()]
param(
  [string]$ApplicationRoot = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path,
  [string]$TdInputDirectory
)
$ErrorActionPreference='Stop'
function Require([bool]$Condition,[string]$Message) { if (!$Condition) { throw $Message } }
$stage=Get-Content -LiteralPath (Join-Path $PSScriptRoot 'Build-X64NativeCiInputs.ps1') -Raw
$provenance=Get-Content -LiteralPath (Join-Path $PSScriptRoot 'Test-NativeInputProvenance.ps1') -Raw
$consumer=Get-Content -LiteralPath (Join-Path $PSScriptRoot 'Invoke-AmugramCiBuild.ps1') -Raw
$project=Join-Path $ApplicationRoot 'Amugram/Amugram.csproj'
[xml]$xml=Get-Content -LiteralPath $project -Raw
$q=[char]39
$condition=$q + '$(Platform)' + $q + ' == ' + $q + 'x64' + $q
$groups=@($xml.SelectNodes("//*[local-name()='ItemGroup' and @Condition]") | Where-Object { $_.GetAttribute('Condition') -eq $condition })
Require ($groups.Count -ge 1) 'Missing x64 item group.'
$tdRefs=@($xml.SelectNodes("//*[local-name()='Reference' and @Include='Telegram.Td']"))
Require ($tdRefs.Count -eq 1) 'Expected one direct TD reference.'
Require ($tdRefs[0].HintPath -eq '$(ProjectDir)..\Libraries\Telegram.Td\x64\Telegram.Td.winmd') 'Invalid TD WinMD path.'
Require ($tdRefs[0].Implementation -eq 'Telegram.Td.dll') 'Missing TD implementation.'
$group=$tdRefs[0].ParentNode
Require ($group.GetAttribute('Condition') -eq $condition) 'TD reference must be x64 only.'
foreach($name in 'Telegram.Td.dll','Telegram.Td.winmd','Telegram.Td.pri','libcrypto-1_1-x64.dll','libssl-1_1-x64.dll','zlib1.dll') {
  Require ($stage.Contains("'$name'")) "Missing staged TD file: $name"
  Require ($consumer.Contains("'$name'")) "Missing CI requirement: $name"
  if ($name -ne 'Telegram.Td.winmd') {
    $items=@($group.SelectNodes("*[local-name()='ReferenceCopyLocalPaths']") | Where-Object { $_.GetAttribute('Include').EndsWith("\$name") })
    Require ($items.Count -eq 1) "Missing or duplicate TD runtime: $name"
  }
}
Require ($stage.Contains('Test-X64TdInputs.ps1') -and $stage.Contains('TdManifestSha256')) 'Producer must validate and pin TD.'
Require ($provenance.Contains('Test-X64TdInputs.ps1') -and $provenance.Contains('TdManifestSha256')) 'Provenance must validate TD.'
Require ($consumer.Contains('Amugram/Libraries/Telegram.Td/x64/')) 'CI must require staged TD.'
if ($TdInputDirectory) { & (Join-Path $PSScriptRoot 'Test-X64TdInputs.ps1') -InputDirectory $TdInputDirectory }
'PASS: x64 TD CI contract.'
