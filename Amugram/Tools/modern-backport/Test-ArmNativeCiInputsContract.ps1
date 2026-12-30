#requires -Version 7.2
$ErrorActionPreference = 'Stop'
$source = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'Build-ArmNativeCiInputs.ps1') -Raw
$tokens = $null
$errors = $null
[void][System.Management.Automation.Language.Parser]::ParseInput($source,[ref]$tokens,[ref]$errors)
if ($errors.Count) { throw ($errors | Out-String) }
foreach ($required in @(
    '[Parameter(Mandatory)][ValidatePattern(',
    '/p:Platform=ARM',
    'out/msvc/uwp/Release/arm',
    'Amugram/ARM/Release/Amugram.Native/Unigram.Native.dll',
    'Amugram/Telegram.Native.Calls/ARM/Release/Telegram.Native.Calls/Merged/Telegram.Native.Calls.winmd',
    'Amugram/ARM/Release/Telegram.Native.Calls/Merged/Telegram.Native.Calls.winmd',
    'Copy-Item -LiteralPath $callsMetadata -Destination $managedMetadata -Force',
    'native-inputs-ARM.json',
    '-Architecture ARM',
    '-WindowsSdkVersion $WindowsSdkVersion',
    '-WebRtcSource $webrtc -Create'
)) {
    if (!$source.Contains($required)) { throw "Missing ARM producer contract: $required" }
}
if ($source -match 'Platform=x64|/Release/x64|/ARM/obj/webrtc') { throw 'Unexpected architecture path.' }
Write-Output 'PASS: ARM native producer source contract.'
