#requires -Version 7.2
$ErrorActionPreference = 'Stop'
foreach ($name in @('Test-NativeInputProvenance.ps1','Invoke-AmugramCiBuild.ps1','Build-AmugramArmRelease.ps1')) {
    $tokens=$null; $errors=$null
    [Management.Automation.Language.Parser]::ParseFile((Join-Path $PSScriptRoot $name),[ref]$tokens,[ref]$errors) | Out-Null
    if ($errors.Count) { throw "Parse failed: $name" }
}
$ci = Get-Content -Raw (Join-Path $PSScriptRoot 'Invoke-AmugramCiBuild.ps1')
if (!$ci.Contains('Test-NativeInputProvenance.ps1') -or !$ci.Contains('WindowsTargetPlatformVersion=$WindowsSdkVersion') -or
    !$ci.Contains('WindowsSdkVersion=$WindowsSdkVersion')) { throw 'CI provenance or SDK pin missing.' }
$arm = Get-Content -Raw (Join-Path $PSScriptRoot 'Build-AmugramArmRelease.ps1')
if (!$arm.Contains('/p:WindowsTargetPlatformVersion=$WindowsSdkVersion')) { throw 'ARM SDK pin missing.' }
'PASS: provenance and SDK build contracts.'
