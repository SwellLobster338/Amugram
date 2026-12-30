#requires -Version 7.2
$ErrorActionPreference = 'Stop'
$build = Join-Path $PSScriptRoot 'Build-AmugramArmRelease.ps1'
$validator = Join-Path $PSScriptRoot 'Test-StoreUploadArtifact.ps1'
$manifestGuard = Join-Path $PSScriptRoot 'StoreManifestCapabilities.ps1'
$manifestTest = Join-Path $PSScriptRoot 'Test-StoreManifestCapabilities.ps1'
$runtimeTargets = Join-Path $PSScriptRoot 'AmugramVenetiumRuntime.targets'
foreach ($file in @($build,$validator,$manifestGuard,$manifestTest)) {
    $tokens = $null; $errors = $null
    [Management.Automation.Language.Parser]::ParseFile($file,[ref]$tokens,[ref]$errors) | Out-Null
    if ($errors.Count) { throw "Parse errors in $file" }
}
$null = [xml][IO.File]::ReadAllText($runtimeTargets)
$text = [IO.File]::ReadAllText($build)
foreach ($required in @('UapAppxPackageBuildMode=StoreUpload','PackageCertificateThumbprint=',
    'AppxPackageDir=', 'Test-StoreUploadArtifact.ps1', 'LocalLegacyIdentity -or $CompileOnly')) {
    if (!$text.Contains($required)) { throw "Missing Store build guard: $required" }
}
$validatorText = [IO.File]::ReadAllText($validator)
if (!$validatorText.Contains("unsigned for Store-side signing") -or !$validatorText.Contains("$hasSignature")) { throw 'Store unsigned-signing support is missing.' }
if (!$validatorText.Contains('Assert-StoreManifestCapabilities $appXml')) { throw 'Packaged Store manifest capability guard is not invoked.' }
& $manifestTest
$runtimeTargetsText = [IO.File]::ReadAllText($runtimeTargets)
if (!$runtimeTargetsText.Contains('ValidateAmugramStoreDiagnostics') -or !$runtimeTargetsText.Contains('AMUGRAM_DIAGNOSTICS')) {
    throw 'Store uploads must reject opt-in diagnostic compilation.'
}
$rejected = $false
try { & $build -StoreUpload -LocalLegacyIdentity } catch {
    if ($_.Exception.Message -like 'StoreUpload cannot be combined*') { $rejected = $true } else { throw }
}
if (!$rejected) { throw 'Conflicting identity modes were not rejected.' }
'PASS: Store build mode source and conflicting-mode guard.'
