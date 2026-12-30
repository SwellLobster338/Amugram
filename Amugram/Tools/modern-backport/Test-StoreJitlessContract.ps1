#requires -Version 7.2
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '../../..')).Path
$build = Join-Path $PSScriptRoot 'Build-AmugramArmRelease.ps1'
$miniHostPath = Join-Path $root 'Amugram/Amugram.Native.Venetium/MiniHost.cpp'
$project = Join-Path $root 'Amugram/Amugram.Native.Venetium/Amugram.Venetium.vcxproj'
$runtimeTargets = Join-Path $PSScriptRoot 'AmugramVenetiumRuntime.targets'

$buildText = [IO.File]::ReadAllText($build)
$hostText = [IO.File]::ReadAllText($miniHostPath)
$projectText = [IO.File]::ReadAllText($project)
$targetsText = [IO.File]::ReadAllText($runtimeTargets)
$manifestPath = Join-Path $root 'Amugram/Amugram/Package.appxmanifest'
$manifestText = [IO.File]::ReadAllText($manifestPath)
$capabilityHelper = Join-Path $PSScriptRoot 'StoreManifestCapabilities.ps1'
$engineHost = [IO.File]::ReadAllText((Join-Path $root 'Amugram/Amugram.Native.Venetium/engine/EngineHost.cpp'))
$engineMain = [IO.File]::ReadAllText((Join-Path $PSScriptRoot 'venetium-miniapp/overlay/venetium_w10m/app/vw_main.cc'))
if ($hostText -notmatch '(?s)#if\s+defined\(AMUGRAM_STORE_UPLOAD\)\s*\|\|\s*defined\(AMUGRAM_LOCAL_JITLESS_PROBE\)\s*params\.jit\s*=\s*false\s*;\s*#else\s*params\.jit\s*=\s*true\s*;\s*#endif') {
    throw 'Mini App host must disable JIT in Store and local jitless probe builds, while retaining it by default.'
}
if (!$buildText.Contains("`$nativeArgs += '/p:StoreUpload=true'") -or
    !$projectText.Contains('AMUGRAM_STORE_UPLOAD;%(PreprocessorDefinitions)') -or
    !$buildText.Contains("`$nativeArgs += '/p:AmugramLocalJitlessProbe=true'") -or
    !$projectText.Contains('AMUGRAM_LOCAL_JITLESS_PROBE;%(PreprocessorDefinitions)')) {
    throw 'StoreUpload must propagate from the release script into the native host compiler.'
}
if ($manifestText -match 'Name="codeGeneration"' -or
    !$buildText.Contains("`$buildArgs += '/p:AmugramDiagnosticsEnabled=false'") -or
    !$buildText.Contains("`$nativeArgs += '/p:AmugramDiagnosticsEnabled=false'")) {
    throw 'The checked-in Store manifest must omit codeGeneration and StoreUpload must explicitly disable managed and native diagnostics.'
}
$capabilityScript = [IO.File]::ReadAllText($capabilityHelper)
if (!$capabilityScript.Contains("GetAttribute('Name') -eq 'codeGeneration'")) {
    throw 'Packaged Store manifests must reject the restricted codeGeneration capability.'
}
if (!$buildText.Contains("[switch]`$Diagnostics") -or
    !$buildText.Contains("`$buildArgs += '/p:AmugramDiagnosticsEnabled=true'") -or
    !$buildText.Contains("`$nativeArgs += '/p:AmugramDiagnosticsEnabled=true'")) {
    throw 'The local opt-in diagnostic property must reach both managed and native builds.'
}
if (!$targetsText.Contains('AMUGRAM_DIAGNOSTICS') -or
    !$projectText.Contains('AMUGRAM_NATIVE_DIAGNOSTICS;%(PreprocessorDefinitions)')) {
    throw 'Managed and native diagnostics compile definitions are incomplete.'
}
if (!$buildText.Contains("`$buildArgs += '/p:StoreUpload=true'") -or
    !$buildText.Contains('-MiniAppRuntimeManifest $storeRuntimeManifest -PythonPath $PythonPath') -or
    !$buildText.Contains("'Test-MiniAppRuntimeStage.ps1'")) {
    throw 'Store ARM must validate the pinned runtime and propagate Store mode to managed targets.'
}
if (!$engineHost.Contains('config.jit = p.jit ? 1 : 0;') -or
    $engineMain -notmatch '(?s)config\.jit\s*\?[^:]+:\s*"--jitless' -or
    $engineMain -notmatch '(?s)else if \(!config\.jit\).*?kJavaScriptFlags,\s*"--jitless"') {
    throw 'The host JIT setting must reach the engine and select the --jitless V8 flags.'
}
$exitHookGuard = '(?s)#if defined\(AMUGRAM_MINI_EXIT_DIAGNOSTICS\)\s*&&\s*\\\s*\(defined\(_DEBUG\)\s*\|\|\s*defined\(AMUGRAM_NATIVE_DIAGNOSTICS\)\).*?mini_exit_diagnostics::Install\(.*?#endif'
if ($engineHost -notmatch $exitHookGuard -or $projectText -match 'AMUGRAM_MINI_EXIT_DIAGNOSTICS') {
    throw 'Native exit hooks must be guarded by both the opt-in hook flag and Debug/Diagnostics, and never enabled by Store.'
}
$missingRuntimeRejected = $false
try { & $build -StoreUpload } catch {
    if ($_.Exception.Message -like '*runtime directory*') { $missingRuntimeRejected = $true } else { throw }
}
if (!$missingRuntimeRejected) { throw 'StoreUpload accepted a missing Mini App runtime.' }
$rejected = $false
try { & $build -StoreUpload -Diagnostics } catch {
    if ($_.Exception.Message -like '*diagnostics*') { $rejected = $true } else { throw }
}
if (!$rejected) { throw 'StoreUpload accepted the local diagnostic switch.' }
'PASS: Store ARM uses the native jitless setting, checked-in and packaged manifests reject codeGeneration, StoreUpload disables both diagnostic builds, and default local builds retain JIT.'
