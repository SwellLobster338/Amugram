#requires -Version 7.2
$ErrorActionPreference = 'Stop'
$build = Join-Path $PSScriptRoot 'Build-AmugramArmRelease.ps1'
$project = Join-Path $PSScriptRoot '../../Amugram.Native.Venetium/Amugram.Venetium.vcxproj'
$tokens = $null; $errors = $null
[Management.Automation.Language.Parser]::ParseFile($build,[ref]$tokens,[ref]$errors) | Out-Null
if ($errors.Count) { throw 'Build script parse errors.' }
$buildText = [IO.File]::ReadAllText($build)
$projectText = [IO.File]::ReadAllText((Resolve-Path $project))
foreach ($required in @(
    '[switch]$LocalJitlessProbe',
    '!$LocalLegacyIdentity -or !$VenetiumRuntimeDir',
    '$StoreUpload -or $CompileOnly -or $Diagnostics -or $LocalJitProbe',
    "`$nativeArgs += '/p:AmugramLocalJitlessProbe=true'"
)) {
    if (!$buildText.Contains($required)) { throw "Missing strict local jitless probe contract: $required" }
}
if (!$projectText.Contains('AmugramLocalJitlessProbe') -or
    !$projectText.Contains('AMUGRAM_LOCAL_JITLESS_PROBE;%(PreprocessorDefinitions)')) {
    throw 'The local jitless probe property does not reach the native compiler.'
}

$rejected = $false
try { & $build -LocalJitlessProbe -LocalLegacyIdentity -VenetiumRuntimeDir 'unused' -Diagnostics }
catch { if ($_.Exception.Message -like '*LocalJitlessProbe*') { $rejected = $true } else { throw } }
if (!$rejected) { throw 'Local jitless probe accepted diagnostics.' }
$rejected = $false
try { & $build -LocalJitlessProbe -LocalLegacyIdentity -VenetiumRuntimeDir 'unused' -LocalJitProbe }
catch { if ($_.Exception.Message -like '*LocalJitlessProbe*') { $rejected = $true } else { throw } }
if (!$rejected) { throw 'Local jitless probe accepted local JIT probe mode.' }
$rejected = $false
try { & $build -LocalJitlessProbe -VenetiumRuntimeDir 'unused' }
catch { if ($_.Exception.Message -like '*LocalJitlessProbe*') { $rejected = $true } else { throw } }
if (!$rejected) { throw 'Local jitless probe accepted a package without legacy local identity.' }
'PASS: local jitless probe is opt-in, legacy-identity-only, and isolated from Store, JIT and diagnostics modes.'
