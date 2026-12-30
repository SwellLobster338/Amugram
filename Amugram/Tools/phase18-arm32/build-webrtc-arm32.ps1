param(
    [string]$DepsRoot = 'C:\Projects\UnigramDeps',
    [string]$WebRtcRoot = 'C:\webrtc',
    [ValidateSet('Debug','Release')][string]$Configuration = 'Debug',
    [switch]$SkipAcquire
)

$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'

# depot_tools / Git for Windows can misdecode a Cyrillic Windows profile path in some
# subprocesses (for example C:\Users\Артём becomes mojibake). Keep the Chromium/WebRTC
# toolchain on an ASCII-only temporary profile and force Git's global config path explicitly.
$toolHome = Join-Path $WebRtcRoot '_phase18_home'
New-Item -ItemType Directory -Force -Path $toolHome | Out-Null
$toolGitConfig = Join-Path $toolHome '.gitconfig'
if (!(Test-Path $toolGitConfig)) {
    New-Item -ItemType File -Force -Path $toolGitConfig | Out-Null
}

# Configure the isolated Git config without consulting the real user profile.
& git config --file $toolGitConfig core.autocrlf false
& git config --file $toolGitConfig core.filemode false
& git config --file $toolGitConfig core.fscache true
& git config --file $toolGitConfig core.preloadindex true
& git config --file $toolGitConfig depot-tools.allowGlobalGitConfig false
if ($LASTEXITCODE -ne 0) {
    throw 'Failed to initialize isolated Git config for depot_tools.'
}

Write-Host "Tool HOME:     $toolHome"
Write-Host "Git config:    $toolGitConfig"

function Run([string]$Name, [scriptblock]$Command) {
    Write-Host "`n=== $Name ===" -ForegroundColor Cyan
    & $Command
    if ($LASTEXITCODE -ne 0) {
        throw "$Name failed with exit code $LASTEXITCODE"
    }
}

Write-Host 'Phase 18.1ao / 19.8f - WebRTC ARM32 Release PFFFT MSVC verification fix' -ForegroundColor Green
Write-Host "DepsRoot:     $DepsRoot"
Write-Host "WebRtcRoot:   $WebRtcRoot"
Write-Host "Configuration:$Configuration"

$vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
if (!(Test-Path $vswhere)) {
    throw "vswhere.exe not found: $vswhere"
}

$vs = & $vswhere -version '[17.0,18.0)' -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.ARM -property installationPath
if (-not $vs) {
    Write-Warning 'VS2022 with ARM C++ tools was not found through the component query. Trying any VS2022 install.'
    $vs = & $vswhere -version '[17.0,18.0)' -latest -products * -property installationPath
}
if (-not $vs) {
    throw 'Visual Studio 2022 was not found.'
}
Write-Host "Visual Studio: $vs"

# Keep this separate from the user's Amugram tree.
if (!(Test-Path (Join-Path $DepsRoot '.git'))) {
    New-Item -ItemType Directory -Force -Path (Split-Path $DepsRoot) | Out-Null
    Run 'Clone UnigramDev/deps' { git clone https://github.com/UnigramDev/deps.git $DepsRoot }
} else {
    Push-Location $DepsRoot
    try {
        Run 'Update UnigramDev/deps' { git fetch origin }
        Run 'Checkout deps/main' { git checkout main }
        Run 'Fast-forward deps/main' { git pull --ff-only origin main }
    } finally { Pop-Location }
}

$build = Join-Path $DepsRoot 'webrtc\build.ps1'
if (!(Test-Path $build)) {
    throw "WebRTC build script not found: $build"
}

# Upstream Amugram publishes only x64/ARM64 binaries today, so its helper rejects ARM32
# before GN even gets a chance to configure it. Make a LOCAL generated copy which adds 'arm'.
$generated = Join-Path $DepsRoot 'webrtc\build-arm32.generated.ps1'
$text = Get-Content $build -Raw

$old = "[ValidateSet('x64', 'arm64')][string[]]`$Arch = @('x64', 'arm64')"
$new = "[ValidateSet('x64', 'arm64', 'arm')][string[]]`$Arch = @('x64', 'arm64')"

if (!$text.Contains($old)) {
    throw 'The deps WebRTC build script changed and the ARM32 patch pattern no longer matches. Send this error back with the current deps build.ps1.'
}

$text = $text.Replace($old, $new)

# Audio-first ARM32 build: libaom/AV1 is not required for the current 1:1 voice-call
# bring-up. Chromium M123 has no Windows ARM32 libaom configuration directory, while
# the GN target still tries to compile arm-neon sources against source/config/win/arm-neon.
# Disable libaom through its official GN arg instead of fabricating a Windows ARM config.
# WebRTC keeps the AV1 absent-stub path, and dav1d is already disabled by deps/build.ps1.
$libaomArgAnchor = 'rtc_disable_metrics=true rtc_include_dav1d_in_internal_decoder_factory=false '
if ($text.Contains('enable_libaom=false')) {
    Write-Host 'deps build script already contains enable_libaom=false'
} elseif ($text.Contains($libaomArgAnchor)) {
    $text = $text.Replace(
        $libaomArgAnchor,
        'rtc_disable_metrics=true rtc_include_dav1d_in_internal_decoder_factory=false enable_libaom=false '
    )
    Write-Host 'Patched deps GN args: enable_libaom=false for ARM32 audio-first build'
} else {
    throw 'Could not locate deps GN args near rtc_include_dav1d_in_internal_decoder_factory. Send current deps\webrtc\build.ps1.'
}



# Use-Patch intentionally probes whether each patch is already applied by running
# `git apply --check --reverse`. A non-zero exit code is NORMAL when the patch still needs to
# be applied. Windows PowerShell 5.1 turns git's stderr from that expected probe into a
# NativeCommandError because the generated deps script uses ErrorActionPreference=Stop.
# Run only this expected-failure probe through cmd.exe with stdout/stderr suppressed; preserve
# LASTEXITCODE so the original Use-Patch logic can still decide whether to apply the patch.
$legacyPatchProbe = '& git apply --check --reverse --ignore-whitespace $Patch 2>$null'
$safePatchProbe = '& cmd.exe /d /c (''git apply --check --reverse --ignore-whitespace "'' + $Patch + ''" >nul 2>nul'')'
if (!$text.Contains($legacyPatchProbe)) {
    throw 'Could not locate the deps WebRTC Use-Patch reverse-check probe. Send the current deps\webrtc\build.ps1.'
}
$text = $text.Replace($legacyPatchProbe, $safePatchProbe)

# The deps script intentionally probes for a possibly-missing `upstream` remote. On Windows
# PowerShell 5.1 the expected failure can become NativeCommandError. Locate that probe and replace
# it with ONE syntactically complete line. Keeping the replacement on one line avoids PowerShell's
# array-expression parsing from accidentally concatenating `$remoteNames = ...` and the following
# `if (...)` when we generate the child script.
$sourceLines = @($text -split "`r?`n")
$probeIndex = -1
for ($i = 0; $i -lt $sourceLines.Count; $i++) {
    if ($sourceLines[$i].Trim() -eq '& git remote get-url upstream *>$null') {
        $probeIndex = $i
        break
    }
}
if ($probeIndex -lt 0) {
    throw 'Could not locate the deps WebRTC upstream probe line. Send the current deps\webrtc\build.ps1.'
}

$indent = ([regex]::Match($sourceLines[$probeIndex], '^\s*')).Value
$skipNextLegacyAdd = $false
if (($probeIndex + 1) -lt $sourceLines.Count) {
    $nextTrimmed = $sourceLines[$probeIndex + 1].Trim()
    if ($nextTrimmed.StartsWith('if ($LASTEXITCODE -ne 0)') -and $nextTrimmed.Contains('git remote add upstream')) {
        $skipNextLegacyAdd = $true
    }
}

# Single-line replacement is deliberate. `git remote` itself succeeds even when no remotes exist,
# so there is no expected native-process failure here.
$safeRemoteLine = $indent + '$remoteNames = @(& git remote 2>$null); if ($remoteNames -notcontains ''upstream'') { Invoke-Checked ''git remote add'' { & git remote add upstream $ForkUrl } } else { Invoke-Checked ''git remote set-url'' { & git remote set-url upstream $ForkUrl } }'

$outLines = New-Object 'System.Collections.Generic.List[string]'
for ($i = 0; $i -lt $sourceLines.Count; $i++) {
    if ($i -eq $probeIndex) {
        [void]$outLines.Add($safeRemoteLine)
        if ($skipNextLegacyAdd) { $i++ }
        continue
    }
    [void]$outLines.Add($sourceLines[$i])
}
$text = [string]::Join("`r`n", $outLines)

# Chromium M123's //build/config/rust.gni parses a Windows Rust target triple even when
# Rust is disabled for this downstream WebRTC build. Windows ARM32 is missing from that mapping,
# so GN aborts before any C++ target can be generated. Phase 18.1j tried to detect an existing
# ARM branch by scanning a fixed 24-line window. That was too broad: it accidentally saw the
# later generic `rust_target_arch` ARM branch and reported "already patched" while the Windows
# `rust_abi_target` block was still unchanged. Patch the exact Windows x86 -> fallback boundary.
$rustCompatChild = @'
# Phase 18.1m: allow GN to parse Chromium Rust config for Windows/UWP ARM32.
$rustGni = Join-Path $Src 'build\config\rust.gni'
if (-not (Test-Path $rustGni)) { throw "missing Rust GN config: $rustGni" }
$rustLines = [System.Collections.Generic.List[string]](Get-Content $rustGni)

$isWin = -1
for ($ri = 0; $ri -lt $rustLines.Count; $ri++) {
    if ($rustLines[$ri].Trim() -eq '} else if (is_win) {') { $isWin = $ri; break }
}
if ($isWin -lt 0) { throw 'Could not find is_win block in build/config/rust.gni' }

# Find the Windows x86 target branch. The ARM32 branch belongs in this same inner CPU chain,
# immediately before its final `else { assert(false, "Architecture not supported") }`.
$x86Win = -1
$scanEnd = [Math]::Min($rustLines.Count - 1, $isWin + 32)
for ($ri = $isWin + 1; $ri -le $scanEnd; $ri++) {
    if ($rustLines[$ri] -match '^\s*}\s*else if \(current_cpu == "x86"\) \{\s*$') {
        $x86Win = $ri
        break
    }
}
if ($x86Win -lt 0) { throw 'Could not locate Windows x86 Rust target branch.' }

$fallback = -1
for ($ri = $x86Win + 1; $ri -le [Math]::Min($rustLines.Count - 1, $x86Win + 10); $ri++) {
    if ($rustLines[$ri] -match '^\s*}\s*else\s*\{\s*$') {
        $lookEnd = [Math]::Min($rustLines.Count - 1, $ri + 3)
        $hasArchAssert = $false
        for ($rj = $ri + 1; $rj -le $lookEnd; $rj++) {
            if ($rustLines[$rj] -match 'assert\(false,\s*"Architecture not supported"\)') {
                $hasArchAssert = $true
                break
            }
        }
        if ($hasArchAssert) { $fallback = $ri; break }
    }
}
if ($fallback -lt 0) { throw 'Could not locate Windows Rust unsupported-architecture fallback after x86.' }

$alreadyArm = $false
for ($ri = $isWin + 1; $ri -lt $fallback; $ri++) {
    if ($rustLines[$ri] -match 'current_cpu\s*==\s*"arm"') {
        $alreadyArm = $true
        break
    }
}

if (-not $alreadyArm) {
    $line = $rustLines[$fallback]
    $indent = ([regex]::Match($line, '^\s*')).Value
    $replacement = New-Object 'System.Collections.Generic.List[string]'
    [void]$replacement.Add($indent + '} else if (current_cpu == "arm") {')
    [void]$replacement.Add($indent + '  # Windows/UWP ARM32: downstream WebRTC has Rust disabled; parse-only placeholder.')
    [void]$replacement.Add($indent + '  rust_abi_target = ""')
    [void]$replacement.Add($line)
    $rustLines.RemoveAt($fallback)
    for ($rj = $replacement.Count - 1; $rj -ge 0; $rj--) {
        $rustLines.Insert($fallback, $replacement[$rj])
    }
    $utf8NoBom = New-Object System.Text.UTF8Encoding($false)
    [System.IO.File]::WriteAllLines($rustGni, $rustLines, $utf8NoBom)
    '  patched: build/config/rust.gni Windows ARM32 rust_abi_target branch'
} else {
    '  already patched: build/config/rust.gni Windows ARM32 rust_abi_target branch'
}

# Re-read and validate the *Windows rust_abi_target chain*, not the later generic rust_target_arch
# mapping. This turns a bad patch into an immediate useful error instead of another misleading GN run.
$verify = Get-Content $rustGni
$vIsWin = -1
$vAssert = -1
$vArm = -1
for ($ri = 0; $ri -lt $verify.Count; $ri++) {
    if ($verify[$ri].Trim() -eq '} else if (is_win) {') { $vIsWin = $ri; break }
}
if ($vIsWin -ge 0) {
    for ($ri = $vIsWin + 1; $ri -le [Math]::Min($verify.Count - 1, $vIsWin + 32); $ri++) {
        if ($vArm -lt 0 -and $verify[$ri] -match 'current_cpu\s*==\s*"arm"') { $vArm = $ri }
        if ($verify[$ri] -match 'assert\(false,\s*"Architecture not supported"\)') { $vAssert = $ri; break }
    }
}
if ($vArm -lt 0 -or $vAssert -lt 0 -or $vArm -gt $vAssert) {
    throw 'ARM32 Rust compatibility patch validation failed inside the Windows rust_abi_target block.'
}
"  verified Windows ARM32 Rust branch at rust.gni line $($vArm + 1)"
'@

# Chromium M123 pins Windows SDK 10.0.22621.0 in setup_toolchain.py. On newer VS installs
# that SDK can be absent even though a newer complete Windows 10/11 SDK is installed. vcvarsall
# then returns INCLUDE/LIB paths for the missing pinned version and setup_toolchain.py aborts before
# target-specific compilation. For the ARM32 probe choose an actually-installed SDK which contains
# both headers and ARM32 UWP libraries, and keep setup_toolchain.py + vs_toolchain.py in sync.
$sdkCompatChild = @'
# Phase 18.1n: select a complete installed Windows SDK with ARM32 UWP libraries.
$sdkRoot = Join-Path ${env:ProgramFiles(x86)} 'Windows Kits\10'
$includeRoot = Join-Path $sdkRoot 'Include'
$libRoot = Join-Path $sdkRoot 'Lib'
if (-not (Test-Path $includeRoot)) { throw "Windows SDK Include directory is missing: $includeRoot" }
if (-not (Test-Path $libRoot)) { throw "Windows SDK Lib directory is missing: $libRoot" }

$sdkCandidates = @()
Get-ChildItem -Path $includeRoot -Directory -ErrorAction SilentlyContinue | ForEach-Object {
    $v = $null
    if ([version]::TryParse($_.Name, [ref]$v)) {
        $ver = $_.Name
        $required = @(
            (Join-Path $includeRoot "$ver\um"),
            (Join-Path $includeRoot "$ver\shared"),
            (Join-Path $includeRoot "$ver\winrt"),
            (Join-Path $includeRoot "$ver\ucrt"),
            (Join-Path $libRoot "$ver\um\arm"),
            (Join-Path $libRoot "$ver\ucrt\arm")
        )
        $complete = $true
        foreach ($path in $required) {
            if (-not (Test-Path $path)) { $complete = $false; break }
        }
        if ($complete) {
            $sdkCandidates += [pscustomobject]@{ Version = $v; Name = $ver }
        }
    }
}

if ($sdkCandidates.Count -eq 0) {
    $available = @(Get-ChildItem -Path $includeRoot -Directory -ErrorAction SilentlyContinue | Select-Object -ExpandProperty Name)
    throw ("No complete Windows SDK with ARM32 UWP libraries was found under {0}. Include versions seen: {1}. Required paths include Lib\\<version>\\um\\arm and Lib\\<version>\\ucrt\\arm." -f $sdkRoot, ($available -join ', '))
}

# Prefer Chromium M123's original SDK when it is actually installed; otherwise use the newest
# complete SDK. This minimizes unrelated header drift while still allowing current VS installs.
$pinned = $sdkCandidates | Where-Object { $_.Name -eq '10.0.22621.0' } | Select-Object -First 1
if ($pinned) {
    $sdk = $pinned
} else {
    $sdk = $sdkCandidates | Sort-Object Version -Descending | Select-Object -First 1
}
$sdkVersion = $sdk.Name
"  Windows SDK for ARM32: $sdkVersion"

$filesToPatch = @(
    (Join-Path $Src 'build\toolchain\win\setup_toolchain.py'),
    (Join-Path $Src 'build\vs_toolchain.py')
)
$utf8NoBomSdk = New-Object System.Text.UTF8Encoding($false)
foreach ($sdkFile in $filesToPatch) {
    if (-not (Test-Path $sdkFile)) { throw "missing Chromium SDK config: $sdkFile" }
    $sdkText = [System.IO.File]::ReadAllText($sdkFile)
    $rx = "(?m)^SDK_VERSION\s*=\s*'[^']+'\s*$"
    if (-not [regex]::IsMatch($sdkText, $rx)) {
        throw "Could not locate SDK_VERSION in $sdkFile"
    }
    $patchedSdkText = [regex]::Replace($sdkText, $rx, "SDK_VERSION = '$sdkVersion'", 1)
    [System.IO.File]::WriteAllText($sdkFile, $patchedSdkText, $utf8NoBomSdk)
    "  patched SDK_VERSION: $sdkFile -> $sdkVersion"
}
'@


# Chromium M123's build/config/win/BUILD.gn hard-codes NTDDI_WIN10_NI because its
# normal Windows toolchain requires the 22621 SDK. Phase 18 intentionally uses the
# 19041 SDK because it still ships ARM32 UWP libraries. NTDDI_WIN10_NI is NOT defined
# by that older SDK, so the preprocessor evaluates NTDDI_VERSION as 0 and SDK headers
# hide types such as FILE_INFO_BY_HANDLE_CLASS. More importantly, the actual mobile app
# has TargetPlatformMinVersion 10.0.15063.0 (Windows 10 RS2), so compiling WebRTC as if
# Windows 11-era APIs are guaranteed would be wrong for the phone. Pin the header/API
# view to RS2 for this ARM32 UWP build.
$ntddiCompatChild = @'
# Phase 18.1p: make Chromium's Windows API target match Amugram Mobile's minimum OS.
$winBuildGn = Join-Path $Src 'build\config\win\BUILD.gn'
if (-not (Test-Path $winBuildGn)) { throw "missing Windows GN config: $winBuildGn" }

$winGnText = [System.IO.File]::ReadAllText($winBuildGn)
$wantedNtddi = 'NTDDI_VERSION=NTDDI_WIN10_RS2'
if ($winGnText.Contains('"' + $wantedNtddi + '"')) {
    '  already patched: build/config/win/BUILD.gn NTDDI -> WIN10_RS2'
} else {
    $ntddiRx = '"NTDDI_VERSION=NTDDI_[A-Z0-9_]+"\s*,'
    $m = [regex]::Match($winGnText, $ntddiRx)
    if (-not $m.Success) {
        throw 'Could not locate Chromium NTDDI_VERSION define in build/config/win/BUILD.gn'
    }

    "  Chromium NTDDI before ARM32 compatibility patch: $($m.Value.Trim())"
    $winGnText = [regex]::Replace(
        $winGnText,
        $ntddiRx,
        '"' + $wantedNtddi + '",',
        1
    )

    $utf8NoBomWinGn = New-Object System.Text.UTF8Encoding($false)
    [System.IO.File]::WriteAllText($winBuildGn, $winGnText, $utf8NoBomWinGn)
    '  patched: build/config/win/BUILD.gn NTDDI -> WIN10_RS2 (10.0.15063 minimum)'
}

$verifyWinGn = [System.IO.File]::ReadAllText($winBuildGn)
if (-not $verifyWinGn.Contains('"NTDDI_VERSION=NTDDI_WIN10_RS2"')) {
    throw 'Windows NTDDI compatibility patch validation failed.'
}
'  verified NTDDI_VERSION=NTDDI_WIN10_RS2'
'@


# Chromium M123's vs_toolchain.py removed 32-bit Windows ARM from CopyDlls even though
# the UWP GN toolchain still accepts target_cpu="arm". The copy_dlls hook only stages
# VC/UCRT/debugger DLLs into root_build_dir so Chromium-built executables can run.
# Phase 18 is building a static webrtc.lib, so for ARM32 this staging is unnecessary.
# Make CopyDlls a no-op for target_cpu == 'arm' instead of borrowing x86/ARM64 DLLs.
$copyDllCompatChild = @'
# Phase 18.1o: Chromium no longer knows how to stage runtime DLLs for Windows ARM32.
# We only need a static webrtc.lib here, so runtime-DLL staging is intentionally skipped.
$vsToolchainPy = Join-Path $Src 'build\vs_toolchain.py'
if (-not (Test-Path $vsToolchainPy)) { throw "missing Chromium VS toolchain helper: $vsToolchainPy" }
$vsPyText = [System.IO.File]::ReadAllText($vsToolchainPy)
$armNoOp = "def CopyDlls(target_dir, configuration, target_cpu):`r`n  if target_cpu == 'arm':`r`n    return"
$armNoOpLf = "def CopyDlls(target_dir, configuration, target_cpu):`n  if target_cpu == 'arm':`n    return"
if ($vsPyText.Contains($armNoOp) -or $vsPyText.Contains($armNoOpLf)) {
    '  already patched: build/vs_toolchain.py CopyDlls ARM32 static-build no-op'
} else {
    $copyDef = 'def CopyDlls(target_dir, configuration, target_cpu):'
    $copyPos = $vsPyText.IndexOf($copyDef)
    if ($copyPos -lt 0) { throw 'Could not locate CopyDlls() in build/vs_toolchain.py' }
    $lineEnd = $vsPyText.IndexOf("`n", $copyPos)
    if ($lineEnd -lt 0) { throw 'Could not locate end of CopyDlls() definition line.' }
    $newline = "`n"
    if ($lineEnd -gt 0 -and $vsPyText[$lineEnd - 1] -eq "`r") { $newline = "`r`n" }
    $payload = "  if target_cpu == 'arm':" + $newline + "    # Static WebRTC ARM32 build: no runtime DLL staging is required." + $newline + "    return" + $newline
    $vsPyText = $vsPyText.Insert($lineEnd + 1, $payload)
    $utf8NoBomVs = New-Object System.Text.UTF8Encoding($false)
    [System.IO.File]::WriteAllText($vsToolchainPy, $vsPyText, $utf8NoBomVs)
    '  patched: build/vs_toolchain.py CopyDlls ARM32 static-build no-op'
}

# Verify the patch ended up inside CopyDlls and before SetEnvironmentAndGetRuntimeDllDirs().
$verifyVs = [System.IO.File]::ReadAllText($vsToolchainPy)
$vf = $verifyVs.IndexOf('def CopyDlls(target_dir, configuration, target_cpu):')
$va = $verifyVs.IndexOf("if target_cpu == 'arm':", $vf)
$vr = $verifyVs.IndexOf('SetEnvironmentAndGetRuntimeDllDirs()', $vf)
if ($vf -lt 0 -or $va -lt 0 -or $vr -lt 0 -or $va -gt $vr) {
    throw 'CopyDlls ARM32 compatibility patch validation failed.'
}
'  verified CopyDlls ARM32 no-op before runtime DLL discovery'
'@


# Chromium/WebRTC still assumes that every `current_cpu == "arm"` target can use the
# GNU-style ARM .S sources. In the Windows MSVC toolchain that now maps to ml.exe,
# which is the x86 MASM assembler and cannot assemble WebRTC's ARM GNU syntax.
#
# For the first W10M audio-call bring-up, prefer the existing portable C
# implementations on Windows ARM32. They implement the same DSP entry points and
# avoid depending on an ARM assembler path that Chromium removed from modern Win32
# toolchain support. Other platforms keep their optimized ARM assembly.
$armAudioCFallbackChild = @'
# Phase 18.1q: use WebRTC portable C DSP fallbacks on Windows/UWP ARM32.
$commonAudioGn = Join-Path $Src 'common_audio\BUILD.gn'
if (-not (Test-Path $commonAudioGn)) { throw "missing WebRTC common_audio BUILD.gn: $commonAudioGn" }

$caLines = [System.Collections.Generic.List[string]](Get-Content $commonAudioGn)

# 1) Disable GNU ARM .S files only inside common_audio_c_arm_asm for Windows ARM32.
$asmTarget = -1
for ($i = 0; $i -lt $caLines.Count; $i++) {
    if ($caLines[$i] -match '^\s*rtc_source_set\("common_audio_c_arm_asm"\)\s*\{\s*$') {
        $asmTarget = $i
        break
    }
}
if ($asmTarget -lt 0) { throw 'Could not locate common_audio_c_arm_asm target.' }

$asmIf = -1
for ($i = $asmTarget + 1; $i -le [Math]::Min($caLines.Count - 1, $asmTarget + 24); $i++) {
    if ($caLines[$i] -match '^\s*if \(current_cpu == "arm"( && !is_win)?\) \{\s*$') {
        $asmIf = $i
        break
    }
}
if ($asmIf -lt 0) { throw 'Could not locate ARM condition in common_audio_c_arm_asm.' }

if ($caLines[$asmIf] -notmatch '&& !is_win') {
    $caLines[$asmIf] = $caLines[$asmIf] -replace 'if \(current_cpu == "arm"\)', 'if (current_cpu == "arm" && !is_win)'
    '  patched: common_audio_c_arm_asm disabled for Windows ARM32'
} else {
    '  already patched: common_audio_c_arm_asm disabled for Windows ARM32'
}

# 2) Make the portable complex_bit_reverse.c + filter_ar_fast_q12.c implementations
#    participate on Windows ARM32. This WebRTC revision declares common_audio_c
#    as rtc_library(), not rtc_source_set(), so do not key off the target type.
#    Instead patch the unique CPU guard that owns these two portable C sources.
$portableCandidates = @()
for ($i = 0; $i -lt $caLines.Count; $i++) {
    if ($caLines[$i] -match '^\s*if \(current_cpu != "arm" && current_cpu != "mipsel"\) \{\s*$' -or
        $caLines[$i] -match '^\s*if \(\(current_cpu != "arm" \|\| is_win\) && current_cpu != "mipsel"\) \{\s*$') {
        # Make sure this is the block that actually owns the portable DSP files.
        $lookEnd = [Math]::Min($caLines.Count - 1, $i + 10)
        $window = ($caLines[$i..$lookEnd] -join "`n")
        if ($window -match 'signal_processing/complex_bit_reverse\.c' -and
            $window -match 'signal_processing/filter_ar_fast_q12\.c') {
            $portableCandidates += $i
        }
    }
}
if ($portableCandidates.Count -ne 1) {
    throw "Expected exactly one portable common_audio C DSP CPU guard, found $($portableCandidates.Count)."
}
$portableIf = $portableCandidates[0]

if ($caLines[$portableIf] -notmatch '\|\| is_win') {
    $indent = ([regex]::Match($caLines[$portableIf], '^\s*')).Value
    $caLines[$portableIf] = $indent + 'if ((current_cpu != "arm" || is_win) && current_cpu != "mipsel") {'
    '  patched: portable common_audio C DSP enabled for Windows ARM32'
} else {
    '  already patched: portable common_audio C DSP enabled for Windows ARM32'
}

$utf8NoBomAudio = New-Object System.Text.UTF8Encoding($false)
[System.IO.File]::WriteAllLines($commonAudioGn, $caLines, $utf8NoBomAudio)

# 3) spl_sqrt_floor lives in its own target in this WebRTC revision. Use its portable C
#    implementation on Windows ARM32 instead of spl_sqrt_floor_arm.S.
$sqrtGn = Join-Path $Src 'common_audio\third_party\spl_sqrt_floor\BUILD.gn'
if (-not (Test-Path $sqrtGn)) { throw "missing spl_sqrt_floor BUILD.gn: $sqrtGn" }
$sqrtLines = [System.Collections.Generic.List[string]](Get-Content $sqrtGn)

$sqrtArmIf = -1
for ($i = 0; $i -lt $sqrtLines.Count; $i++) {
    if ($sqrtLines[$i] -match '^\s*if \(current_cpu == "arm"( && !is_win)?\) \{\s*$') {
        $sqrtArmIf = $i
        break
    }
}
if ($sqrtArmIf -lt 0) { throw 'Could not locate ARM condition in spl_sqrt_floor BUILD.gn.' }

$hasPortableSqrt = $false
for ($i = 0; $i -lt $sqrtLines.Count; $i++) {
    if ($sqrtLines[$i] -match 'spl_sqrt_floor\.c') {
        $hasPortableSqrt = $true
        break
    }
}
if (-not $hasPortableSqrt) {
    throw 'spl_sqrt_floor.c fallback is missing from this WebRTC revision; refusing to disable ARM assembly.'
}

if ($sqrtLines[$sqrtArmIf] -notmatch '&& !is_win') {
    $sqrtLines[$sqrtArmIf] = $sqrtLines[$sqrtArmIf] -replace 'if \(current_cpu == "arm"\)', 'if (current_cpu == "arm" && !is_win)'
    '  patched: spl_sqrt_floor portable C fallback selected for Windows ARM32'
} else {
    '  already patched: spl_sqrt_floor portable C fallback selected for Windows ARM32'
}
[System.IO.File]::WriteAllLines($sqrtGn, $sqrtLines, $utf8NoBomAudio)

# Validate that the three ARM .S sources are no longer selected by the Windows ARM32 path.
$verifyCa = [System.IO.File]::ReadAllText($commonAudioGn)
$verifySqrt = [System.IO.File]::ReadAllText($sqrtGn)
if (-not $verifyCa.Contains('if (current_cpu == "arm" && !is_win)')) {
    throw 'common_audio ARM assembly exclusion validation failed.'
}
if (-not $verifyCa.Contains('if ((current_cpu != "arm" || is_win) && current_cpu != "mipsel")')) {
    throw 'common_audio portable C fallback validation failed.'
}
if (-not $verifySqrt.Contains('if (current_cpu == "arm" && !is_win)')) {
    throw 'spl_sqrt_floor portable C fallback validation failed.'
}
'  verified Windows ARM32 common_audio uses portable C DSP instead of GNU .S files'
'@


# The portable .c source selection from phase18.1q/r is not sufficient by itself:
# signal_processing_library.h/spl_inl.h also select an old GCC-style ARMv7 inline
# assembly header whenever WEBRTC_ARCH_ARM_V7 is defined. MSVC ARM32 does define
# WEBRTC_ARCH_ARM_V7, but it cannot compile `__asm __volatile("...")`.
#
# On Windows ARM32 select WebRTC's generic inline DSP helpers and the matching
# generic multiplication macros. This keeps WEBRTC_ARCH_ARM_V7/WEBRTC_HAS_NEON
# intact globally, so unrelated NEON C/C++ paths are not disabled.
$armInlineAsmFallbackChild = @'
# Phase 18.1s: bypass GCC ARMv7 inline asm on Windows/UWP ARM32.
$splInl = Join-Path $Src 'common_audio\signal_processing\include\spl_inl.h'
$splLib = Join-Path $Src 'common_audio\signal_processing\include\signal_processing_library.h'
if (-not (Test-Path $splInl)) { throw "missing spl_inl.h: $splInl" }
if (-not (Test-Path $splLib)) { throw "missing signal_processing_library.h: $splLib" }

$utf8NoBomSpl = New-Object System.Text.UTF8Encoding($false)

$splText = [System.IO.File]::ReadAllText($splInl)
$oldArmHeaderGuard = '#ifdef WEBRTC_ARCH_ARM_V7'
$newArmHeaderGuard = '#if defined(WEBRTC_ARCH_ARM_V7) && !defined(WEBRTC_WIN)'
if ($splText.Contains($oldArmHeaderGuard)) {
    $splText = $splText.Replace($oldArmHeaderGuard, $newArmHeaderGuard)
    [System.IO.File]::WriteAllText($splInl, $splText, $utf8NoBomSpl)
    '  patched: spl_inl.h uses generic inline DSP helpers on Windows ARM32'
} elseif ($splText.Contains($newArmHeaderGuard)) {
    '  already patched: spl_inl.h Windows ARM32 generic inline DSP helpers'
} else {
    throw 'Could not locate WEBRTC_ARCH_ARM_V7 header-selection guard in spl_inl.h.'
}

$libText = [System.IO.File]::ReadAllText($splLib)
$oldMulGuard = '#ifndef WEBRTC_ARCH_ARM_V7'
$newMulGuard = '#if !defined(WEBRTC_ARCH_ARM_V7) || defined(WEBRTC_WIN)'
if ($libText.Contains($oldMulGuard)) {
    # There should be one legacy guard controlling the generic MUL macros.
    $count = ([regex]::Matches($libText, [regex]::Escape($oldMulGuard))).Count
    if ($count -ne 1) {
        throw "Expected one WEBRTC_ARCH_ARM_V7 generic-macro guard in signal_processing_library.h, found $count."
    }
    $libText = $libText.Replace($oldMulGuard, $newMulGuard)
    [System.IO.File]::WriteAllText($splLib, $libText, $utf8NoBomSpl)
    '  patched: signal_processing_library.h generic MUL macros enabled on Windows ARM32'
} elseif ($libText.Contains($newMulGuard)) {
    '  already patched: signal_processing_library.h Windows ARM32 generic MUL macros'
} else {
    throw 'Could not locate generic MUL macro WEBRTC_ARCH_ARM_V7 guard in signal_processing_library.h.'
}

$verifySpl = [System.IO.File]::ReadAllText($splInl)
$verifyLib = [System.IO.File]::ReadAllText($splLib)
if (-not $verifySpl.Contains('#if defined(WEBRTC_ARCH_ARM_V7) && !defined(WEBRTC_WIN)')) {
    throw 'spl_inl.h Windows ARM32 inline-asm exclusion validation failed.'
}
if (-not $verifyLib.Contains('#if !defined(WEBRTC_ARCH_ARM_V7) || defined(WEBRTC_WIN)')) {
    throw 'signal_processing_library.h Windows ARM32 generic macro validation failed.'
}
'  verified Windows ARM32 no longer includes spl_inl_armv7.h and has generic SPL macros'
'@



# A few old WebRTC C/C++ files still select GCC-style ARMv7 inline assembly
# directly from WEBRTC_ARCH_ARM_V7. MSVC ARM32 cannot compile GCC extended asm.
# Keep ARMv7/NEON globally enabled, but route these specific files through their
# existing portable C/C++ branches on Windows ARM32.
$armLegacyGccAsmFallbackChild = @'
# Phase 18.1t: bypass remaining GCC ARMv7 inline asm on Windows/UWP ARM32.
$utf8NoBomLegacyAsm = New-Object System.Text.UTF8Encoding($false)

function Patch-ArmV7IfdefToPortableWindows([string]$Path, [string]$Label) {
    if (-not (Test-Path $Path)) { throw "missing $Label source: $Path" }
    $t = [System.IO.File]::ReadAllText($Path)
    $old = '#ifdef WEBRTC_ARCH_ARM_V7'
    $new = '#if defined(WEBRTC_ARCH_ARM_V7) && !defined(WEBRTC_WIN)'
    $oldCount = ([regex]::Matches($t, [regex]::Escape($old))).Count
    if ($oldCount -gt 0) {
        $t = $t.Replace($old, $new)
        [System.IO.File]::WriteAllText($Path, $t, $utf8NoBomLegacyAsm)
        "  patched: $Label excludes GCC ARMv7 inline asm on Windows ARM32 ($oldCount guard(s))"
    } elseif ($t.Contains($new)) {
        "  already patched: $Label Windows ARM32 portable path"
    } else {
        throw "Could not locate WEBRTC_ARCH_ARM_V7 asm guard in $Label."
    }

    $verify = [System.IO.File]::ReadAllText($Path)
    if ($verify.Contains($old)) {
        throw "$Label still contains an unpatched #ifdef WEBRTC_ARCH_ARM_V7 guard."
    }
    if (-not $verify.Contains($new)) {
        throw "$Label Windows ARM32 portable-path validation failed."
    }
}

# resample_by_2.c contains smlawb/smmla GCC extended asm. Its #else branch is
# already the generic implementation based on WEBRTC_SPL_SCALEDIFF32.
$resampleBy2 = Join-Path $Src 'common_audio\signal_processing\resample_by_2.c'
Patch-ArmV7IfdefToPortableWindows $resampleBy2 'resample_by_2.c'

# complex_fft.c has several pkhbt/smlsd/smladx GCC asm blocks, each paired with
# an existing scalar C branch. Route only Windows ARM32 to those scalar branches.
$complexFft = Join-Path $Src 'common_audio\signal_processing\complex_fft.c'
Patch-ArmV7IfdefToPortableWindows $complexFft 'complex_fft.c'

# AECM also has one GCC ARMv7 magnitude-calculation block in current WebRTC.
# Its generic branch needs tmp16no2, whose declaration is guarded by the inverse
# ARMv7 condition, so patch both sides together when this file is present.
$aecm = Join-Path $Src 'modules\audio_processing\aecm\aecm_core_c.cc'
if (Test-Path $aecm) {
    $a = [System.IO.File]::ReadAllText($aecm)
    if ($a.Contains('__asm') -and $a.Contains('WEBRTC_ARCH_ARM_V7')) {
        $oldIf = '#ifdef WEBRTC_ARCH_ARM_V7'
        $newIf = '#if defined(WEBRTC_ARCH_ARM_V7) && !defined(WEBRTC_WIN)'
        $oldIfCount = ([regex]::Matches($a, [regex]::Escape($oldIf))).Count
        if ($oldIfCount -gt 0) { $a = $a.Replace($oldIf, $newIf) }

        $oldNot = '#ifndef WEBRTC_ARCH_ARM_V7'
        $newNot = '#if !defined(WEBRTC_ARCH_ARM_V7) || defined(WEBRTC_WIN)'
        $oldNotCount = ([regex]::Matches($a, [regex]::Escape($oldNot))).Count
        if ($oldNotCount -gt 0) { $a = $a.Replace($oldNot, $newNot) }

        [System.IO.File]::WriteAllText($aecm, $a, $utf8NoBomLegacyAsm)
        "  patched: aecm_core_c.cc Windows ARM32 uses generic magnitude path ($oldIfCount ARM guard(s), $oldNotCount inverse guard(s))"

        $av = [System.IO.File]::ReadAllText($aecm)
        if ($av.Contains($oldIf) -or $av.Contains($oldNot)) {
            throw 'aecm_core_c.cc still contains an unpatched ARMv7-only GCC asm/declaration guard.'
        }
    } else {
        '  aecm_core_c.cc has no ARMv7 GCC asm in this revision; no patch needed'
    }
} else {
    '  aecm_core_c.cc not present in this revision; no patch needed'
}

'  verified remaining known legacy ARMv7 GCC asm sites use portable Windows ARM32 paths'
'@


# WebRTC's denormal disabler enables its ARM path solely from WEBRTC_ARCH_ARM_FAMILY,
# but that implementation uses GCC/Clang extended asm (vmrs/vmsr). MSVC ARM32 does not
# support that asm syntax. The public header explicitly describes this facility as a
# no-op when the compiler is unsupported, so make the ARM implementation require Clang.
# This keeps the optimization for supported compilers while making MSVC/W10M use the
# already-existing no-op DenormalDisabler implementation.
$denormalFallbackChild = @'
# Phase 18.1v: DenormalDisabler ARM register asm is GCC/Clang-only.
$denormalCc = Join-Path $Src 'system_wrappers\source\denormal_disabler.cc'
if (-not (Test-Path $denormalCc)) {
    throw "missing WebRTC denormal_disabler.cc: $denormalCc"
}

$denormalLines = [System.Collections.Generic.List[string]](Get-Content $denormalCc)

# The M123 file has:
#   #if defined(WEBRTC_DENORMAL_DISABLER_X86_SUPPORTED) || \
#       defined(WEBRTC_ARCH_ARM_FAMILY)
# but whitespace and line-ending layout differs across checkouts. Locate the
# support-macro preprocessor block structurally instead of exact string matching.
$supportX86 = -1
for ($i = 0; $i -lt $denormalLines.Count; $i++) {
    if ($denormalLines[$i] -match '^\s*#if\s+defined\(WEBRTC_DENORMAL_DISABLER_X86_SUPPORTED\)') {
        $supportX86 = $i
        break
    }
}
if ($supportX86 -lt 0) {
    throw 'Could not locate DenormalDisabler support #if block.'
}

$armSupportLine = -1
for ($i = $supportX86; $i -le [Math]::Min($denormalLines.Count - 1, $supportX86 + 5); $i++) {
    if ($denormalLines[$i] -match 'defined\(WEBRTC_ARCH_ARM_FAMILY\)') {
        $armSupportLine = $i
        break
    }
}
if ($armSupportLine -lt 0) {
    throw "Found DenormalDisabler support #if at line $($supportX86 + 1), but no ARM_FAMILY clause nearby."
}

if ($denormalLines[$armSupportLine] -match 'defined\(__clang__\)') {
    '  already patched: DenormalDisabler ARM asm requires Clang'
} else {
    $denormalLines[$armSupportLine] = $denormalLines[$armSupportLine] -replace `
        'defined\(WEBRTC_ARCH_ARM_FAMILY\)', `
        '(defined(WEBRTC_ARCH_ARM_FAMILY) && defined(__clang__))'
    '  patched: DenormalDisabler ARM asm requires Clang; MSVC ARM32 uses no-op path'
}

$utf8NoBomDenormal = New-Object System.Text.UTF8Encoding($false)
[System.IO.File]::WriteAllLines($denormalCc, $denormalLines, $utf8NoBomDenormal)

# Verify only the support macro was changed and that the no-op implementation is
# still present for unsupported compilers.
$verifyDenormal = [System.IO.File]::ReadAllText($denormalCc)
if ($verifyDenormal -notmatch '(?s)#if\s+defined\(WEBRTC_DENORMAL_DISABLER_X86_SUPPORTED\).*?\(defined\(WEBRTC_ARCH_ARM_FAMILY\)\s*&&\s*defined\(__clang__\)\)') {
    throw 'DenormalDisabler Clang-only ARM support guard validation failed.'
}
if ($verifyDenormal -notmatch 'bool\s+DenormalDisabler::IsSupported\(\)\s*\{\s*return\s+false;') {
    throw 'DenormalDisabler no-op fallback implementation is missing; refusing patch.'
}
'  verified MSVC ARM32 selects existing no-op DenormalDisabler path'
'@


# Batch the next predictable MSVC/ARM32 compatibility problems instead of waiting
# for Ninja to expose them one source file at a time.
$msvcArm32BatchChild = @'
# Phase 18.1x: broad MSVC ARM32 compatibility batch.
#
# Rule for this batch:
# - the CURRENT known blocker is fixed with a deterministic compatibility shim;
# - predictive fixes are best-effort and must not abort the build just because
#   a future dependency revision has different formatting.

$utf8NoBomBatch = New-Object System.Text.UTF8Encoding($false)

# ---------------------------------------------------------------------------
# 1) BoringSSL <stdalign.h> on native MSVC C11.
#
# The current compile uses /std:c11, so BoringSSL sees __STDC_VERSION__ and
# includes <stdalign.h> before reaching its own _MSC_VER fallback. The ARM32
# MSVC/UWP installation does not ship that header.
#
# Do NOT rewrite BoringSSL's version-sensitive conditional. Put a tiny
# compatibility header in BoringSSL's own include directory instead. That
# directory is already on every BoringSSL compile command, so angle-bracket
# includes resolve it naturally.
# ---------------------------------------------------------------------------
$boringRoot = Join-Path $Src 'third_party\boringssl\src'
$boringInclude = Join-Path $boringRoot 'include'
$boringInternal = Join-Path $boringRoot 'crypto\internal.h'

if (-not (Test-Path $boringInternal)) {
    throw "missing BoringSSL internal.h: $boringInternal"
}
if (-not (Test-Path $boringInclude)) {
    throw "missing BoringSSL include directory: $boringInclude"
}

$stdalignShim = Join-Path $boringInclude 'stdalign.h'
$stdalignBody = @"
/* Phase 18.1x: native MSVC C11 compatibility for BoringSSL on Windows ARM32. */
#ifndef UNIGRAM_WEBRTC_MSVC_STDALIGN_H_
#define UNIGRAM_WEBRTC_MSVC_STDALIGN_H_

#if defined(_MSC_VER) && !defined(__clang__)
#ifndef alignas
#define alignas(x) __declspec(align(x))
#endif
#ifndef alignof
#define alignof __alignof
#endif
#else
#error "This local stdalign.h shim is only intended for native MSVC."
#endif

#endif
"@
[System.IO.File]::WriteAllText($stdalignShim, $stdalignBody, $utf8NoBomBatch)
"  patched: BoringSSL local stdalign.h shim -> $stdalignShim"

if (-not (Test-Path $stdalignShim)) {
    throw 'BoringSSL stdalign.h shim creation failed.'
}
$verifyStdalign = [System.IO.File]::ReadAllText($stdalignShim)
if ($verifyStdalign -notmatch '__declspec\(align\(x\)\)' -or
    $verifyStdalign -notmatch '#define\s+alignof\s+__alignof') {
    throw 'BoringSSL stdalign.h shim validation failed.'
}
'  verified BoringSSL native MSVC alignas/alignof compatibility'

# ---------------------------------------------------------------------------
# 2) BoringSSL C11 atomics.
#
# Adjacent likely failure: after stdalign.h, native MSVC C11 may satisfy
# BoringSSL's __STDC_VERSION__ check and then select <stdatomic.h>. Force native
# MSVC onto BoringSSL's already-existing OPENSSL_WINDOWS_ATOMIC path by defining
# the standard "atomics unavailable" macro before its feature probe.
# ---------------------------------------------------------------------------
$bi = [System.Collections.Generic.List[string]](Get-Content $boringInternal)

$alreadyNoAtomics = $false
for ($i = 0; $i -lt $bi.Count; $i++) {
    if ($bi[$i] -match 'UNIGRAM_WEBRTC_MSVC_NO_C11_ATOMICS') {
        $alreadyNoAtomics = $true
        break
    }
}

if (-not $alreadyNoAtomics) {
    $insertAfter = -1
    for ($i = 0; $i -lt $bi.Count; $i++) {
        if ($bi[$i].Trim() -eq '#include <string.h>') {
            $insertAfter = $i
            break
        }
    }

    if ($insertAfter -lt 0) {
        # Fall back to placing it immediately after the include guard define.
        for ($i = 0; $i -lt $bi.Count; $i++) {
            if ($bi[$i] -match '^\s*#define\s+OPENSSL_HEADER_CRYPTO_INTERNAL_H') {
                $insertAfter = $i
                break
            }
        }
    }

    if ($insertAfter -lt 0) {
        throw 'Could not find a safe insertion point in BoringSSL crypto/internal.h.'
    }

    $atomicsCompat = @(
        '',
        '/* UNIGRAM_WEBRTC_MSVC_NO_C11_ATOMICS: use BoringSSL Windows atomics on cl.exe. */',
        '#if defined(_MSC_VER) && !defined(__clang__) && !defined(__STDC_NO_ATOMICS__)',
        '#define __STDC_NO_ATOMICS__ 1',
        '#endif',
        ''
    )
    for ($j = $atomicsCompat.Count - 1; $j -ge 0; $j--) {
        $bi.Insert($insertAfter + 1, $atomicsCompat[$j])
    }
    [System.IO.File]::WriteAllLines($boringInternal, $bi, $utf8NoBomBatch)
    '  patched: BoringSSL native MSVC forced to Windows atomics fallback'
} else {
    '  already patched: BoringSSL native MSVC Windows atomics fallback'
}

$verifyInternal = [System.IO.File]::ReadAllText($boringInternal)
if ($verifyInternal -notmatch '__STDC_NO_ATOMICS__\s+1') {
    throw 'BoringSSL native MSVC atomics compatibility validation failed.'
}
'  verified BoringSSL will not require stdatomic.h on native MSVC'

# ---------------------------------------------------------------------------
# 3) BoringSSL assembler selection - predictive, best-effort.
#
# M123-era BUILD.gn variants differ. Handle the common forms, but never stop the
# build merely because a speculative layout differs. If Windows ARM32 already
# reaches :no_asm_config, leave it alone.
# ---------------------------------------------------------------------------
$boringGn = Join-Path $Src 'third_party\boringssl\BUILD.gn'
if (Test-Path $boringGn) {
    $bgText = [System.IO.File]::ReadAllText($boringGn)
    $bgOriginal = $bgText
    $asmPatched = $false

    # Newer Chromium layout: special no-asm branch begins at if (is_msan).
    if ($bgText -match 'MSan instrumentation is incompatible with assembly optimizations' -and
        $bgText -match '(?m)^\s*if \(is_msan\) \{') {
        $bgText = [regex]::Replace(
            $bgText,
            '(?m)^(\s*)if \(is_msan\) \{',
            '$1if (is_msan || (is_win && current_cpu == "arm")) {',
            1
        )
        $asmPatched = $true
        '  patched: BoringSSL Windows ARM32 routed to no-asm config (modern layout)'
    }
    # Older layout: Windows branch should only own x86/x64 NASM.
    elseif ($bgText -match '(?m)^\s*if \(is_win && !is_msan && current_cpu != "arm64"\) \{') {
        $bgText = [regex]::Replace(
            $bgText,
            '(?m)^(\s*)if \(is_win && !is_msan && current_cpu != "arm64"\) \{',
            '$1if (is_win && !is_msan && (current_cpu == "x86" || current_cpu == "x64")) {',
            1
        )
        $asmPatched = $true
        '  patched: BoringSSL Windows assembler branch restricted to x86/x64'
    }
    elseif ($bgText -match '(?m)^\s*if \(is_win && !is_msan\) \{') {
        $bgText = [regex]::Replace(
            $bgText,
            '(?m)^(\s*)if \(is_win && !is_msan\) \{',
            '$1if (is_win && !is_msan && (current_cpu == "x86" || current_cpu == "x64")) {',
            1
        )
        $asmPatched = $true
        '  patched: legacy BoringSSL Windows assembler branch restricted to x86/x64'
    }
    elseif ($bgText -match '(?s)current_cpu == "arm".*?public_configs\s*=\s*\[\s*":no_asm_config"\s*\]') {
        '  BoringSSL BUILD.gn already exposes a no-asm fallback for ARM'
    }
    else {
        '  note: BoringSSL ASM layout not recognized; predictive ASM rewrite skipped'
    }

    if ($asmPatched -and $bgText -ne $bgOriginal) {
        [System.IO.File]::WriteAllText($boringGn, $bgText, $utf8NoBomBatch)
    }
} else {
    '  note: BoringSSL BUILD.gn not found; predictive ASM rewrite skipped'
}

# ---------------------------------------------------------------------------
# 4) Chromium -mfpu=neon on cl.exe - predictive, best-effort.
#
# MSVC ARM ignores this GCC/Clang option and emits D9002 for every object. NEON
# intrinsics still come from arm_neon.h, so only suppress the command-line flag
# for native Windows MSVC.
# ---------------------------------------------------------------------------
$compilerGn = Join-Path $Src 'build\config\compiler\BUILD.gn'
if (Test-Path $compilerGn) {
    $cgText = [System.IO.File]::ReadAllText($compilerGn)
    $cgOriginal = $cgText

    if ($cgText -match 'config\("compiler_arm_fpu"\)') {
        if ($cgText -match 'if \(current_cpu == "arm" && !is_ios && \(!is_win \|\| is_clang\)\)') {
            '  already patched: native MSVC ARM32 does not receive compiler_arm_fpu flags'
        }
        elseif ($cgText -match 'if \(current_cpu == "arm" && !is_ios\)') {
            $cgText = $cgText.Replace(
                'if (current_cpu == "arm" && !is_ios)',
                'if (current_cpu == "arm" && !is_ios && (!is_win || is_clang))'
            )
            '  patched: -mfpu/-marm compiler_arm_fpu flags suppressed for native MSVC ARM32'
        }
        else {
            '  note: compiler_arm_fpu condition layout differs; warning-only flag rewrite skipped'
        }
    } else {
        '  note: compiler_arm_fpu config not found; warning-only flag rewrite skipped'
    }

    if ($cgText -ne $cgOriginal) {
        [System.IO.File]::WriteAllText($compilerGn, $cgText, $utf8NoBomBatch)
    }
} else {
    '  note: compiler BUILD.gn not found; warning-only flag rewrite skipped'
}

# ---------------------------------------------------------------------------
# 5) Preflight diagnostics.
#
# phase18.1x recursively opened essentially the whole WebRTC checkout with
# Get-ChildItem + Select-String. On Windows that can take many minutes and looks
# exactly like a hang. It was diagnostic-only and did not affect correctness.
#
# Keep the build path fast: rely on GN/Ninja to prove which files actually enter
# the Windows ARM32 graph. We will batch-fix every real FAILED target from the log.
# ---------------------------------------------------------------------------
'  preflight: full recursive asm scan skipped (diagnostic-only; was too slow on Windows)'
'  preflight: continuing directly to GN/Ninja'

'@


# Current 18.1y failure: BoringSSL's generic GAS source set is being handed to
# the Windows ARM32 MSVC assembler (ml.exe). Those generated lists even contain
# Apple AArch64 .S files, which must never enter this toolchain. Route the
# boringssl_asm target to BoringSSL's existing OPENSSL_NO_ASM config on Win/ARM32.
$boringSslArm32NoAsmChild = @'
# Phase 18.1z: force BoringSSL no-asm on native Windows ARM32.
$utf8NoBomBoringAsm = New-Object System.Text.UTF8Encoding($false)
$boringGn = Join-Path $Src 'third_party\boringssl\BUILD.gn'
if (-not (Test-Path $boringGn)) {
    throw "missing BoringSSL BUILD.gn: $boringGn"
}

$bg = [System.Collections.Generic.List[string]](Get-Content $boringGn)
$patchedBoringAsm = $false
$verifiedBoringAsm = $false

# Preferred/current layout:
#
# source_set("boringssl_asm") {
#   ...
#   sources = rebase_path(bcm_sources_asm + crypto_sources_asm, ".", "src")
# }
#
# Keep the target, but make Windows ARM32 source-less and propagate
# :no_asm_config (OPENSSL_NO_ASM). Other platforms are unchanged.
for ($targetIndex = 0; $targetIndex -lt $bg.Count; $targetIndex++) {
    if ($bg[$targetIndex] -notmatch '^\s*source_set\("boringssl_asm"\)\s*\{\s*$') {
        continue
    }

    $depth = 0
    $targetEnd = -1
    for ($i = $targetIndex; $i -lt $bg.Count; $i++) {
        $opens = ([regex]::Matches($bg[$i], '\{')).Count
        $closes = ([regex]::Matches($bg[$i], '\}')).Count
        $depth += $opens
        $depth -= $closes
        if ($i -gt $targetIndex -and $depth -eq 0) {
            $targetEnd = $i
            break
        }
    }
    if ($targetEnd -lt 0) {
        throw 'Could not determine end of BoringSSL boringssl_asm source_set.'
    }

    # Already patched?
    $targetWindow = ($bg[$targetIndex..$targetEnd] -join "`n")
    if ($targetWindow -match 'is_win\s*&&\s*current_cpu\s*==\s*"arm"' -and
        $targetWindow -match 'no_asm_config') {
        $verifiedBoringAsm = $true
        '  already patched: BoringSSL Windows ARM32 uses no_asm_config'
        break
    }

    $sourceLine = -1
    for ($i = $targetIndex + 1; $i -lt $targetEnd; $i++) {
        if ($bg[$i] -match '^\s*sources\s*=\s*.*crypto_sources_asm') {
            $sourceLine = $i
            break
        }
        if ($bg[$i] -match '^\s*sources\s*=\s*crypto_sources_asm\s*$') {
            $sourceLine = $i
            break
        }
    }

    if ($sourceLine -ge 0) {
        $indent = ([regex]::Match($bg[$sourceLine], '^\s*')).Value
        $originalSource = $bg[$sourceLine].Trim()
        $replacement = @(
            $indent + 'if (is_win && current_cpu == "arm") {',
            $indent + '  sources = []',
            $indent + '  public_configs = [ ":no_asm_config" ]',
            $indent + '} else {',
            $indent + '  ' + $originalSource,
            $indent + '}'
        )
        $bg.RemoveAt($sourceLine)
        for ($j = $replacement.Count - 1; $j -ge 0; $j--) {
            $bg.Insert($sourceLine, $replacement[$j])
        }
        $patchedBoringAsm = $true
        $verifiedBoringAsm = $true
        '  patched: BoringSSL generic ASM source_set disabled on Windows ARM32'
        break
    }
}

# Older Chromium/BoringSSL layout:
# if (is_win && !is_msan && current_cpu != "arm64") { ... NASM/YASM ... }
# Restrict it to actual x86/x64, so ARM32 falls into the source_set branch where
# the normal per-arch fallback sets :no_asm_config.
if (-not $verifiedBoringAsm) {
    for ($i = 0; $i -lt $bg.Count; $i++) {
        if ($bg[$i] -match '^\s*if \(is_win && !is_msan && current_cpu != "arm64"\) \{\s*$') {
            $indent = ([regex]::Match($bg[$i], '^\s*')).Value
            $bg[$i] = $indent + 'if (is_win && !is_msan && (current_cpu == "x86" || current_cpu == "x64")) {'
            $patchedBoringAsm = $true
            $verifiedBoringAsm = $true
            '  patched: legacy BoringSSL Windows assembler branch restricted to x86/x64'
            break
        }
    }
}

if (-not $verifiedBoringAsm) {
    throw 'Could not locate a safe BoringSSL boringssl_asm source-selection point for Windows ARM32.'
}

# Proactively make test_support_asm source-less too if this newer layout is
# present. It is usually not built for our library, but avoids the same failure
# if a dependency pulls it in later.
for ($targetIndex = 0; $targetIndex -lt $bg.Count; $targetIndex++) {
    if ($bg[$targetIndex] -notmatch '^\s*source_set\("test_support_asm"\)\s*\{\s*$') {
        continue
    }
    $depth = 0
    $targetEnd = -1
    for ($i = $targetIndex; $i -lt $bg.Count; $i++) {
        $depth += ([regex]::Matches($bg[$i], '\{')).Count
        $depth -= ([regex]::Matches($bg[$i], '\}')).Count
        if ($i -gt $targetIndex -and $depth -eq 0) {
            $targetEnd = $i
            break
        }
    }
    if ($targetEnd -lt 0) { continue }

    $window = ($bg[$targetIndex..$targetEnd] -join "`n")
    if ($window -match 'is_win\s*&&\s*current_cpu\s*==\s*"arm"') {
        break
    }

    $sourceLine = -1
    for ($i = $targetIndex + 1; $i -lt $targetEnd; $i++) {
        if ($bg[$i] -match '^\s*sources\s*=\s*.*test_support_sources_asm') {
            $sourceLine = $i
            break
        }
    }
    if ($sourceLine -ge 0) {
        $indent = ([regex]::Match($bg[$sourceLine], '^\s*')).Value
        $originalSource = $bg[$sourceLine].Trim()
        $replacement = @(
            $indent + 'if (is_win && current_cpu == "arm") {',
            $indent + '  sources = []',
            $indent + '} else {',
            $indent + '  ' + $originalSource,
            $indent + '}'
        )
        $bg.RemoveAt($sourceLine)
        for ($j = $replacement.Count - 1; $j -ge 0; $j--) {
            $bg.Insert($sourceLine, $replacement[$j])
        }
        '  patched: BoringSSL test_support_asm disabled on Windows ARM32'
        break
    }
}

if ($patchedBoringAsm) {
    [System.IO.File]::WriteAllLines($boringGn, $bg, $utf8NoBomBoringAsm)
}

$verifyBoringGn = [System.IO.File]::ReadAllText($boringGn)
if ($verifyBoringGn -notmatch 'is_win\s*&&\s*current_cpu\s*==\s*"arm"' -and
    $verifyBoringGn -notmatch 'current_cpu == "x86".*current_cpu == "x64"') {
    throw 'BoringSSL Windows ARM32 no-asm validation failed.'
}
'  verified BoringSSL ARM32 will not feed .S files to ml.exe'

# Diagnostic quality-of-life: localized ml.exe output is not UTF-8 and Chromium's
# wrapper currently masks the real assembler error with UnicodeDecodeError.
# Make decoding tolerant so any future assembler failure prints its actual text.
$toolWrapper = Join-Path $Src 'build\toolchain\win\tool_wrapper.py'
if (Test-Path $toolWrapper) {
    $tw = [System.IO.File]::ReadAllText($toolWrapper)
    if ($tw.Contains("out.decode('utf8').splitlines()")) {
        $tw = $tw.Replace("out.decode('utf8').splitlines()", "out.decode('utf8', errors='replace').splitlines()")
        [System.IO.File]::WriteAllText($toolWrapper, $tw, $utf8NoBomBoringAsm)
        '  patched: tool_wrapper.py no longer masks localized assembler errors with UnicodeDecodeError'
    } elseif ($tw.Contains('out.decode("utf8").splitlines()')) {
        $tw = $tw.Replace('out.decode("utf8").splitlines()', 'out.decode("utf8", errors="replace").splitlines()')
        [System.IO.File]::WriteAllText($toolWrapper, $tw, $utf8NoBomBoringAsm)
        '  patched: tool_wrapper.py no longer masks localized assembler errors with UnicodeDecodeError'
    } else {
        '  note: tool_wrapper.py decode layout differs; diagnostic decode fix skipped'
    }
}

# Remove GCC/Clang-only ARM command-line flags from this dedicated native MSVC
# ARM32 build checkout. Earlier pattern-based logic was intentionally cautious
# and skipped this revision; here we remove only exact flag literals that cl.exe
# already ignores. The checkout is reset by the next sync, so other platforms
# are unaffected.
$compilerGn = Join-Path $Src 'build\config\compiler\BUILD.gn'
if (Test-Path $compilerGn) {
    $cg = [System.IO.File]::ReadAllText($compilerGn)
    $beforeCg = $cg

    $cg = [regex]::Replace($cg, '(?m)^\s*"-mfpu=neon",?\s*\r?\n', '')
    $cg = [regex]::Replace($cg, '(?m)^\s*"-marm",?\s*\r?\n', '')

    # Handle compact one-line arrays too.
    $cg = $cg.Replace('" -mfpu=neon "', '')
    $cg = $cg.Replace('"-mfpu=neon", ', '')
    $cg = $cg.Replace(', "-mfpu=neon"', '')
    $cg = $cg.Replace('"-marm", ', '')
    $cg = $cg.Replace(', "-marm"', '')

    if ($cg -ne $beforeCg) {
        [System.IO.File]::WriteAllText($compilerGn, $cg, $utf8NoBomBoringAsm)
        '  patched: removed GCC-only -mfpu=neon/-marm literals from native MSVC ARM32 build config'
    } else {
        '  note: no exact -mfpu=neon/-marm literals found in compiler BUILD.gn'
    }
}
'@


if (-not $text.Contains('enable_libaom=false')) {
    throw 'ARM32 audio-first GN args validation failed: enable_libaom=false is missing.'
}
Write-Host 'Verified generated deps GN args: enable_libaom=false (AV1/libaom disabled for voice-call bring-up)'

# Phase 18.1ad: remove libvpx/VP8/VP9 from the ARM32 voice-call build.
# M123 still pulls //third_party/libvpx through video-coding targets even after
# the root concrete codec adapters are pruned. Its Windows ARM32 path then tries
# to run ads2gas.pl through an external perl.exe and would later need ARM
# assembly support that this modern Chromium MSVC toolchain no longer provides.
#
# These two libvpx knobs are native WebRTC GN args declared by this exact fork.
# The separate phase18.1ab root-prune already removes concrete video codec adapters.
$videoCodecGnArgs = @(
    'rtc_build_libvpx=false',
    'rtc_libvpx_build_vp9=false'
)

foreach ($arg in $videoCodecGnArgs) {
    if (-not $text.Contains($arg)) {
        $anchor = 'enable_libaom=false '
        if (-not $text.Contains($anchor)) {
            throw "Could not locate audio-first GN args anchor while adding $arg."
        }
        $text = $text.Replace($anchor, $anchor + $arg + ' ')
        Write-Host "Patched deps GN args: $arg"
    } else {
        Write-Host "deps GN args already contain $arg"
    }
}

foreach ($arg in $videoCodecGnArgs) {
    if (-not $text.Contains($arg)) {
        throw "ARM32 audio-first GN args validation failed: $arg is missing."
    }
}
Write-Host 'Verified generated deps GN args: libvpx/VP8/VP9 disabled; concrete video codec adapters are already pruned separately'


# M123's root //BUILD.gn directly depends on concrete software-video codec
# adapters even when enable_libaom=false. For the ARM32 voice-call bring-up,
# prune those concrete codec adapters from the root webrtc static library.
# The generic video API/template targets remain, so video types still compile,
# but libaom/libvpx/OpenH264/dav1d implementations are not dragged into this
# audio-first build graph.
$audioOnlyCodecPruneChild = @'
# Phase 18.1ab: prune concrete software-video codec adapters on Windows ARM32.
$rootGn = Join-Path $Src 'BUILD.gn'
if (-not (Test-Path $rootGn)) {
    throw "missing WebRTC root BUILD.gn: $rootGn"
}

$rootLines = [System.Collections.Generic.List[string]](Get-Content $rootGn)

$codecDeps = @(
    'api/video_codecs:video_decoder_factory_template_dav1d_adapter',
    'api/video_codecs:video_decoder_factory_template_libvpx_vp8_adapter',
    'api/video_codecs:video_decoder_factory_template_libvpx_vp9_adapter',
    'api/video_codecs:video_decoder_factory_template_open_h264_adapter',
    'api/video_codecs:video_encoder_factory_template_libaom_av1_adapter',
    'api/video_codecs:video_encoder_factory_template_libvpx_vp8_adapter',
    'api/video_codecs:video_encoder_factory_template_libvpx_vp9_adapter',
    'api/video_codecs:video_encoder_factory_template_open_h264_adapter'
)

$removed = New-Object 'System.Collections.Generic.List[string]'
for ($i = $rootLines.Count - 1; $i -ge 0; $i--) {
    $trimmed = $rootLines[$i].Trim().Trim('"', ',')
    if ($codecDeps -contains $trimmed) {
        [void]$removed.Add($trimmed)
        $rootLines.RemoveAt($i)
    }
}

# The M123 root webrtc target is known to list these adapters directly.
# We require at least the libaom adapter to have been found; otherwise the
# source layout changed and silently continuing would leave the known blocker.
if (-not ($removed -contains 'api/video_codecs:video_encoder_factory_template_libaom_av1_adapter')) {
    throw 'Could not locate the root libaom AV1 adapter dependency in BUILD.gn.'
}

$utf8NoBomCodecPrune = New-Object System.Text.UTF8Encoding($false)
[System.IO.File]::WriteAllLines($rootGn, $rootLines, $utf8NoBomCodecPrune)

"  patched: pruned $($removed.Count) concrete software-video codec adapter dependency/dependencies from root webrtc target"
$removed | Sort-Object | ForEach-Object { "    pruned: $_" }

$verifyRoot = [System.IO.File]::ReadAllText($rootGn)
foreach ($dep in $codecDeps) {
    if ($verifyRoot.Contains('"' + $dep + '",')) {
        throw "Audio-first codec prune validation failed; dependency still present: $dep"
    }
}

# Keep the generic video factory templates. tgcalls/WebRTC code can still use
# video API types, but no concrete codec implementation is linked for this
# first voice-only ARM32 build.
if (-not $verifyRoot.Contains('"api/video_codecs:video_decoder_factory_template",') -or
    -not $verifyRoot.Contains('"api/video_codecs:video_encoder_factory_template",')) {
    throw 'Generic WebRTC video factory template targets disappeared unexpectedly.'
}

'  verified root webrtc target keeps generic video APIs but no concrete software-video codec adapters'

# Also make the libaom target itself unreachable from accidental direct use in
# the audio-first graph. Do not rewrite libaom sources; GN reachability should
# simply remove the whole third_party/libaom subtree.
'@


# The remaining failures in the current graph are all libjpeg-turbo ARM NEON C
# routines. MSVC ARM32 accepts many NEON intrinsics, but this libjpeg-turbo
# revision relies on aggregate intrinsic forms/prototypes that cl.exe does not
# implement compatibly. libjpeg-turbo already ships jsimd_none.c as its portable
# fallback, so select that only for native Windows ARM32.
#
# At the same time, fix Chromium's global compiler_arm_fpu config so native
# cl.exe no longer receives GCC-only -mfpu=neon/-marm flags. This does NOT
# disable MSVC's ARM NEON intrinsics; it only removes unsupported CLI switches.
$msvcArm32PortableSimdChild = @'
# Phase 18.1ac: libjpeg-turbo portable SIMD fallback + clean MSVC ARM flags.
$utf8NoBomAc = New-Object System.Text.UTF8Encoding($false)

# ---------------------------------------------------------------------------
# 1) libjpeg-turbo: use jsimd_none.c on native Windows ARM32.
# ---------------------------------------------------------------------------
$jpegGn = Join-Path $Src 'third_party\libjpeg_turbo\BUILD.gn'
if (-not (Test-Path $jpegGn)) {
    throw "missing libjpeg-turbo BUILD.gn: $jpegGn"
}

$jpegText = [System.IO.File]::ReadAllText($jpegGn)
$jpegBefore = $jpegText

$oldArmNeon = '((current_cpu == "arm" || current_cpu == "arm64") && arm_use_neon)'
$newArmNeon = '((current_cpu == "arm" || current_cpu == "arm64") && arm_use_neon && !(is_win && current_cpu == "arm"))'

# Some nearby libjpeg-turbo rolls format the same predicate without the outer
# parentheses. Cover both forms, but only inside this dependency's BUILD.gn.
$countParen = ([regex]::Matches($jpegText, [regex]::Escape($oldArmNeon))).Count
if ($countParen -gt 0) {
    $jpegText = $jpegText.Replace($oldArmNeon, $newArmNeon)
}

$oldArmNeonFlat = '(current_cpu == "arm" || current_cpu == "arm64") && arm_use_neon'
$newArmNeonFlat = '(current_cpu == "arm" || current_cpu == "arm64") && arm_use_neon && !(is_win && current_cpu == "arm")'
$countFlat = 0
if (-not $jpegText.Contains($newArmNeonFlat)) {
    $countFlat = ([regex]::Matches($jpegText, [regex]::Escape($oldArmNeonFlat))).Count
    if ($countFlat -gt 0) {
        $jpegText = $jpegText.Replace($oldArmNeonFlat, $newArmNeonFlat)
    }
}

# Newer Chromium rolls sometimes omit arm_use_neon around the static_library
# source selection. Handle only the specific `simd` target block in that case.
if ($jpegText -eq $jpegBefore) {
    $lines = [System.Collections.Generic.List[string]]($jpegText -split "`r?`n")
    $simdStart = -1
    for ($i = 0; $i -lt $lines.Count; $i++) {
        if ($lines[$i] -match '^\s*static_library\("simd"\)\s*\{\s*$') {
            $simdStart = $i
            break
        }
    }
    if ($simdStart -lt 0) {
        throw 'Could not locate libjpeg-turbo static_library("simd").'
    }

    $depth = 0
    $simdEnd = -1
    for ($i = $simdStart; $i -lt $lines.Count; $i++) {
        $depth += ([regex]::Matches($lines[$i], '\{')).Count
        $depth -= ([regex]::Matches($lines[$i], '\}')).Count
        if ($i -gt $simdStart -and $depth -eq 0) {
            $simdEnd = $i
            break
        }
    }
    if ($simdEnd -lt 0) {
        throw 'Could not determine end of libjpeg-turbo simd target.'
    }

    $patchedSpecific = $false
    for ($i = $simdStart + 1; $i -lt $simdEnd; $i++) {
        if ($lines[$i] -match '^\s*\}\s*else if \(\(current_cpu == "arm" \|\| current_cpu == "arm64"\)\)\s*\{\s*$') {
            $lines[$i] = $lines[$i] -replace '\)\s*\{\s*$', ' && !(is_win && current_cpu == "arm")) {'
            $patchedSpecific = $true
            break
        }
    }

    if ($patchedSpecific) {
        $jpegText = ($lines -join "`r`n")
    }
}

if ($jpegText -eq $jpegBefore) {
    if ($jpegText -match 'is_win\s*&&\s*current_cpu\s*==\s*"arm"' -and
        $jpegText -match 'jsimd_none\.c') {
        '  already patched: libjpeg-turbo Windows ARM32 portable SIMD fallback'
    } else {
        throw 'Could not locate a safe libjpeg-turbo ARM NEON selection predicate.'
    }
} else {
    [System.IO.File]::WriteAllText($jpegGn, $jpegText, $utf8NoBomAc)
    '  patched: libjpeg-turbo ARM NEON path excluded for native Windows ARM32'
}

$verifyJpeg = [System.IO.File]::ReadAllText($jpegGn)

if ($verifyJpeg -notmatch 'jsimd_none\.c') {
    throw 'libjpeg-turbo portable jsimd_none.c fallback is missing.'
}

# The critical source-selection predicate must now exclude native Windows ARM32.
if ($verifyJpeg -notmatch 'arm_use_neon\s*&&\s*!\(is_win\s*&&\s*current_cpu\s*==\s*"arm"\)' -and
    $verifyJpeg -notmatch 'current_cpu == "arm64"\)\s*&&\s*!\(is_win\s*&&\s*current_cpu\s*==\s*"arm"\)') {
    throw 'libjpeg-turbo Windows ARM32 NEON exclusion validation failed.'
}

'  verified libjpeg-turbo Windows ARM32 falls back to jsimd_none.c instead of NEON C routines'

# ---------------------------------------------------------------------------
# 2) Chromium compiler_arm_fpu: do not pass GCC-only ARM flags to cl.exe.
# ---------------------------------------------------------------------------
$compilerGn = Join-Path $Src 'build\config\compiler\BUILD.gn'
if (-not (Test-Path $compilerGn)) {
    throw "missing Chromium compiler BUILD.gn: $compilerGn"
}

$cgLines = [System.Collections.Generic.List[string]](Get-Content $compilerGn)

$configStart = -1
for ($i = 0; $i -lt $cgLines.Count; $i++) {
    if ($cgLines[$i] -match '^\s*config\("compiler_arm_fpu"\)\s*\{\s*$') {
        $configStart = $i
        break
    }
}
if ($configStart -lt 0) {
    throw 'Could not locate compiler_arm_fpu config.'
}

$armIf = -1
for ($i = $configStart + 1; $i -le [Math]::Min($cgLines.Count - 1, $configStart + 10); $i++) {
    if ($cgLines[$i] -match 'current_cpu\s*==\s*"arm"' -and $cgLines[$i] -match '\{\s*$') {
        $armIf = $i
        break
    }
}
if ($armIf -lt 0) {
    throw 'Could not locate compiler_arm_fpu ARM condition.'
}

if ($cgLines[$armIf] -match '!\s*is_win\s*\|\|\s*is_clang') {
    '  already patched: compiler_arm_fpu excludes native Windows MSVC'
} else {
    $line = $cgLines[$armIf]
    $brace = $line.LastIndexOf('{')
    $close = $line.LastIndexOf(')', $brace)
    if ($brace -lt 0 -or $close -lt 0) {
        throw 'compiler_arm_fpu ARM condition formatting is unsupported.'
    }

    $cgLines[$armIf] = $line.Substring(0, $close) +
        ' && (!is_win || is_clang)' +
        $line.Substring($close)

    [System.IO.File]::WriteAllLines($compilerGn, $cgLines, $utf8NoBomAc)
    '  patched: compiler_arm_fpu GCC-only flags disabled for native Windows MSVC ARM32'
}

$verifyCg = [System.IO.File]::ReadAllText($compilerGn)
if ($verifyCg -notmatch '(?s)config\("compiler_arm_fpu"\).*?current_cpu\s*==\s*"arm".*?!is_win\s*\|\|\s*is_clang') {
    throw 'compiler_arm_fpu native-MSVC exclusion validation failed.'
}
'  verified cl.exe ARM32 will no longer receive compiler_arm_fpu -mfpu/-marm switches'
'@


$libvpxAudioOnlyVerifyChild = @'
# Phase 18.1ad: verify the M123 checkout actually declares the GN knobs used
# by the audio-first build before GN parses args.
$webrtcGni = Join-Path $Src 'webrtc.gni'
if (-not (Test-Path $webrtcGni)) {
    throw "missing WebRTC webrtc.gni: $webrtcGni"
}

$gniText = [System.IO.File]::ReadAllText($webrtcGni)
foreach ($name in @(
    'rtc_build_libvpx',
    'rtc_libvpx_build_vp9'
)) {
    if (-not $gniText.Contains($name)) {
        throw "WebRTC M123 checkout does not declare expected libvpx GN arg: $name"
    }
}

if ($gniText.Contains('rtc_include_builtin_video_codecs')) {
    '  note: this checkout also declares rtc_include_builtin_video_codecs, but it is not required because concrete codec adapters are pruned directly'
} elseif ($gniText.Contains('rtc_use_builtin_sw_codecs')) {
    '  note: this checkout uses rtc_use_builtin_sw_codecs naming; root codec adapters are already pruned directly'
} else {
    '  note: this fork has no builtin-video-codecs GN knob; root codec adapters are already pruned directly'
}

'  verified M123 declares rtc_build_libvpx / rtc_libvpx_build_vp9'
'  audio-first build will not require perl/ads2gas for libvpx ARM assembly'
'@


# rtc_build_libvpx=false correctly removes //third_party/libvpx itself, but this
# M123 fork still compiles the WebRTC wrapper libraries whose .cc files include
# vpx/vp8cx.h and vpx/vp8dx.h unconditionally. For the audio-first Windows ARM32
# build, keep those GN targets present for dependency compatibility but make
# their source lists empty. This avoids both the missing headers and future
# unresolved build-time libvpx assembly requirements.
$libvpxWrapperStubChild = @'
# Phase 18.1ag: source-less libvpx wrapper targets for Windows ARM32 audio-only.
$videoCodingGn = Join-Path $Src 'modules\video_coding\BUILD.gn'
if (-not (Test-Path $videoCodingGn)) {
    throw "missing modules/video_coding/BUILD.gn: $videoCodingGn"
}

$utf8NoBomAg = New-Object System.Text.UTF8Encoding($false)
$lines = [System.Collections.Generic.List[string]](Get-Content $videoCodingGn)

function Add-Arm32EmptySourcesOverride {
    param(
        [System.Collections.Generic.List[string]]$Lines,
        [string]$TargetName
    )

    $start = -1
    for ($i = 0; $i -lt $Lines.Count; $i++) {
        if ($Lines[$i] -match ('^\s*rtc_(?:library|static_library|source_set)\("' + [regex]::Escape($TargetName) + '"\)\s*\{\s*$')) {
            $start = $i
            break
        }
    }
    if ($start -lt 0) {
        throw "Could not locate modules/video_coding target: $TargetName"
    }

    $depth = 0
    $end = -1
    for ($i = $start; $i -lt $Lines.Count; $i++) {
        $depth += ([regex]::Matches($Lines[$i], '\{')).Count
        $depth -= ([regex]::Matches($Lines[$i], '\}')).Count
        if ($i -gt $start -and $depth -eq 0) {
            $end = $i
            break
        }
    }
    if ($end -lt 0) {
        throw "Could not determine end of target: $TargetName"
    }

    $window = ($Lines[$start..$end] -join "`n")
    if ($window -match 'UNIGRAM_ARM32_AUDIO_ONLY_LIBVPX_STUB') {
        "  already patched: $TargetName is source-less on Windows ARM32 audio-only"
        return
    }

    # Insert immediately before the target's closing brace so this assignment
    # overrides every earlier `sources =` / `sources +=` in the target.
    $indent = ([regex]::Match($Lines[$start], '^\s*')).Value + '  '
    $block = @(
        '',
        $indent + '# UNIGRAM_ARM32_AUDIO_ONLY_LIBVPX_STUB',
        $indent + 'if (is_win && current_cpu == "arm" && !rtc_build_libvpx) {',
        $indent + '  sources = []',
        $indent + '}'
    )
    for ($j = $block.Count - 1; $j -ge 0; $j--) {
        $Lines.Insert($end, $block[$j])
    }

    "  patched: $TargetName sources disabled on Windows ARM32 when rtc_build_libvpx=false"
}

foreach ($target in @(
    'webrtc_libvpx_interface',
    'webrtc_vp8',
    'webrtc_vp9'
)) {
    Add-Arm32EmptySourcesOverride -Lines $lines -TargetName $target
}

[System.IO.File]::WriteAllLines($videoCodingGn, $lines, $utf8NoBomAg)

$verify = [System.IO.File]::ReadAllText($videoCodingGn)
foreach ($target in @(
    'webrtc_libvpx_interface',
    'webrtc_vp8',
    'webrtc_vp9'
)) {
    $targetRegex = '(?s)rtc_(?:library|static_library|source_set)\("' +
        [regex]::Escape($target) +
        '"\)\s*\{.*?UNIGRAM_ARM32_AUDIO_ONLY_LIBVPX_STUB.*?sources\s*=\s*\[\s*\]'
    if ($verify -notmatch $targetRegex) {
        throw "libvpx wrapper source-less validation failed: $target"
    }
}
'  verified libvpx interface + VP8 + VP9 wrapper .cc files are out of the Windows ARM32 audio-first graph'
'@


# Current graph is now down to two real failures:
# 1) Opus ARM RTCD conversion requires external perl.exe.
# 2) PFFFT falls into its intended scalar fallback, but MSVC rejects the
#    GCC-only `#warning` directive before it can define PFFFT_SIMD_DISABLE.
#
# Keep Opus itself enabled (it is required for Telegram voice calls), but use its
# portable fixed-point C implementation on native Windows ARM32. Keep PFFFT too,
# and make its existing scalar fallback MSVC-compatible.
$portableAudioThirdPartyChild = @'
# Phase 18.1ah: portable Opus + PFFFT for native Windows ARM32.
$utf8NoBomAh = New-Object System.Text.UTF8Encoding($false)

# ---------------------------------------------------------------------------
# 1) Opus: retain the codec, disable only ARM asm/RTCD optimization on cl.exe.
# ---------------------------------------------------------------------------
$opusGn = Join-Path $Src 'third_party\opus\BUILD.gn'
if (-not (Test-Path $opusGn)) {
    throw "missing Opus BUILD.gn: $opusGn"
}

$opusText = [System.IO.File]::ReadAllText($opusGn)
if ($opusText -notmatch 'use_opus_arm_optimization') {
    throw 'Could not locate use_opus_arm_optimization in third_party/opus/BUILD.gn.'
}

$rtcdName = $null
if ($opusText -match 'use_opus_arm_rtcd') {
    $rtcdName = 'use_opus_arm_rtcd'
} elseif ($opusText -match 'use_opus_rtcd') {
    $rtcdName = 'use_opus_rtcd'
} else {
    throw 'Could not locate Opus ARM RTCD variable in third_party/opus/BUILD.gn.'
}

$opusMarker = '# UNIGRAM_WIN_ARM32_PORTABLE_OPUS'
if ($opusText -notmatch [regex]::Escape($opusMarker)) {
    $configMatch = [regex]::Match($opusText, '(?m)^config\("opus_config"\)\s*\{')
    if (-not $configMatch.Success) {
        throw 'Could not locate config("opus_config") insertion point.'
    }

    $override = @"
# UNIGRAM_WIN_ARM32_PORTABLE_OPUS
# Native MSVC ARM32 cannot consume the legacy GNU/Perl ARM assembly pipeline.
# Keep Opus fixed-point C enabled, but turn off only ARM-specific optimization.
if (is_win && current_cpu == "arm" && !is_clang) {
  use_opus_arm_optimization = false
  $rtcdName = false
}

"@

    $opusText = $opusText.Insert($configMatch.Index, $override)
    [System.IO.File]::WriteAllText($opusGn, $opusText, $utf8NoBomAh)
    '  patched: Opus native Windows ARM32 uses portable fixed-point C (ARM asm/RTCD disabled)'
} else {
    '  already patched: Opus native Windows ARM32 portable fixed-point C override'
}

$verifyOpus = [System.IO.File]::ReadAllText($opusGn)
if ($verifyOpus -notmatch '(?s)UNIGRAM_WIN_ARM32_PORTABLE_OPUS.*?use_opus_arm_optimization\s*=\s*false') {
    throw 'Opus portable ARM32 override validation failed.'
}
if ($verifyOpus -notmatch ('(?s)UNIGRAM_WIN_ARM32_PORTABLE_OPUS.*?' + [regex]::Escape($rtcdName) + '\s*=\s*false')) {
    throw 'Opus RTCD-disable validation failed.'
}
if ($verifyOpus -notmatch 'source_set\("opus"\)|rtc_source_set\("opus"\)|static_library\("opus"\)') {
    throw 'Opus codec target is missing unexpectedly; refusing to continue.'
}
'  verified Opus codec target remains enabled while convert_rtcd_assembler is unreachable on native MSVC ARM32'

# ---------------------------------------------------------------------------
# 2) PFFFT: preserve its built-in scalar fallback, make #warning MSVC-safe.
# ---------------------------------------------------------------------------
$pffftC = Join-Path $Src 'third_party\pffft\src\pffft.c'
if (-not (Test-Path $pffftC)) {
    throw "missing PFFFT source: $pffftC"
}

$pffftText = [System.IO.File]::ReadAllText($pffftC)
$pffftMarker = 'UNIGRAM_MSVC_PFFFT_WARNING_COMPAT'

if ($pffftText -notmatch $pffftMarker) {
    $warningRegex = '(?m)^(\s*)#\s*warning\s+"building with simd disabled[^"]*";?\s*$'
    $m = [regex]::Match($pffftText, $warningRegex)
    if (-not $m.Success) {
        throw 'Could not locate the PFFFT scalar-fallback #warning directive.'
    }

    $indent = $m.Groups[1].Value
    $replacement = @"
${indent}/* UNIGRAM_MSVC_PFFFT_WARNING_COMPAT */
${indent}# if defined(_MSC_VER)
${indent}#  pragma message("PFFFT: building with SIMD disabled; using scalar fallback")
${indent}# else
$($m.Value)
${indent}# endif
"@
    $pffftText = $pffftText.Remove($m.Index, $m.Length).Insert($m.Index, $replacement)
    [System.IO.File]::WriteAllText($pffftC, $pffftText, $utf8NoBomAh)
    '  patched: PFFFT GCC #warning translated to MSVC pragma message; scalar fallback preserved'
} else {
    '  already patched: PFFFT MSVC scalar-fallback warning compatibility'
}

$verifyPffft = [System.IO.File]::ReadAllText($pffftC)
if ($verifyPffft -notmatch 'UNIGRAM_MSVC_PFFFT_WARNING_COMPAT' -or
    $verifyPffft -notmatch 'PFFFT_SIMD_DISABLE') {
    throw 'PFFFT scalar fallback validation failed.'
}
'  verified PFFFT native MSVC ARM32 will compile its existing scalar implementation'

# PFFFT's GN config also carries a GCC/Clang-only -Wno-shadow flag
# unconditionally. Native MSVC interprets it as /Wno-shadow and fails with
# D8021, so keep that flag only for Clang.
$pffftGn = Join-Path $Src 'third_party\pffft\BUILD.gn'
if (-not (Test-Path $pffftGn)) {
    throw "missing PFFFT BUILD.gn: $pffftGn"
}

$pffftGnText = [System.IO.File]::ReadAllText($pffftGn)
$pffftGnBefore = $pffftGnText
$pffftFlagPattern = '(?m)^(\s*)cflags\s*=\s*\[\s*"-Wno-shadow"\s*\]\s*$'
$pffftFlagMatch = [System.Text.RegularExpressions.Regex]::Match(
    $pffftGnText, $pffftFlagPattern)

if ($pffftFlagMatch.Success) {
    $indent = $pffftFlagMatch.Groups[1].Value
    $replacement = @"
${indent}if (is_clang) {
${indent}  cflags = [ "-Wno-shadow" ]
${indent}} else {
${indent}  cflags = []
${indent}}
"@
    $pffftGnText = $pffftGnText.Remove(
        $pffftFlagMatch.Index, $pffftFlagMatch.Length).Insert(
        $pffftFlagMatch.Index, $replacement)
}

if ($pffftGnText -ne $pffftGnBefore) {
    [System.IO.File]::WriteAllText($pffftGn, $pffftGnText, $utf8NoBomAh)
    '  patched: PFFFT -Wno-shadow is now Clang-only; native MSVC gets no GCC warning flag'
} elseif ($pffftGnText -match '(?s)if\s*\(\s*is_clang\s*\).*?"-Wno-shadow"') {
    '  already patched: PFFFT -Wno-shadow is Clang-only'
} else {
    throw 'Could not locate or verify PFFFT -Wno-shadow GN flag.'
}

$verifyPffftGn = [System.IO.File]::ReadAllText($pffftGn)

# Do not reject the cflags line merely because it still exists: after the patch
# it is expected to exist *inside* the is_clang guard. 19.8e used a line-only
# regex here, so it falsely treated the guarded line as unconditional and
# aborted before GN/Ninja. Verify the complete guarded block instead.
$pffftGuardPattern = '(?s)if\s*\(\s*is_clang\s*\)\s*\{\s*cflags\s*=\s*\[\s*"-Wno-shadow"\s*\]\s*\}\s*else\s*\{\s*cflags\s*=\s*\[\s*\]\s*\}'
if ($verifyPffftGn -notmatch $pffftGuardPattern) {
    throw 'PFFFT -Wno-shadow is not protected by the expected is_clang guard.'
}

# Also reject a second standalone assignment elsewhere in BUILD.gn. Remove the
# known guarded block first, then scan the remainder for an exact assignment.
$pffftGuardRegex = New-Object System.Text.RegularExpressions.Regex($pffftGuardPattern)
$pffftOutsideGuard = $pffftGuardRegex.Replace($verifyPffftGn, '', 1)
if ($pffftOutsideGuard -match '(?m)^\s*cflags\s*=\s*\[\s*"-Wno-shadow"\s*\]\s*$') {
    throw 'PFFFT BUILD.gn still contains an additional unguarded -Wno-shadow assignment.'
}
'  verified PFFFT -Wno-shadow is guarded by is_clang; native MSVC will not receive it'

# ---------------------------------------------------------------------------
# 3) Remove remaining direct GCC-only -mfpu=neon flags from WebRTC audio
#    processing targets on native Windows MSVC ARM32. These are warning-only
#    today, but removing them keeps future failures/logs clean.
# ---------------------------------------------------------------------------
$apmGn = Join-Path $Src 'modules\audio_processing\BUILD.gn'
if (Test-Path $apmGn) {
    $apmText = [System.IO.File]::ReadAllText($apmGn)
    $apmBefore = $apmText

    # Wrap simple direct assignments. This is deliberately narrow: only exact
    # -mfpu=neon assignments are changed, and only in audio_processing.
    $apmText = [regex]::Replace(
        $apmText,
        '(?m)^(\s*)cflags\s*=\s*\[\s*"-mfpu=neon"\s*\]\s*$',
        '$1if (!is_win || is_clang) {' + "`r`n" +
        '$1  cflags = [ "-mfpu=neon" ]' + "`r`n" +
        '$1}',
        [System.Text.RegularExpressions.RegexOptions]::None
    )

    if ($apmText -ne $apmBefore) {
        [System.IO.File]::WriteAllText($apmGn, $apmText, $utf8NoBomAh)
        '  patched: direct audio_processing -mfpu=neon flags suppressed for native MSVC ARM32'
    } else {
        '  note: no exact direct audio_processing -mfpu=neon assignment found; warning cleanup skipped'
    }
}
'@


# The latest build compiled all objects and reached the final obj/webrtc.lib
# archive step. Chromium's ExecLinkWrapper then crashed because localized
# lib.exe output is not valid UTF-8. Make all strict UTF-8 decodes in this
# wrapper tolerant so the actual lib.exe result can pass through.
$msvcCxx20CompatChild = @'
# Phase 18.1aj / 19.8a:
# This WebRTC revision contains standard C++20 designated initializers in
# api/test/metrics/metrics_accumulator.cc. Chromium's native MSVC branch still
# emits /std:c++17, which fails with C7555 on VS2022.
#
# The dedicated C:\webrtc checkout is used only for this ARM32 build, so upgrade
# the MSVC language mode in compiler/BUILD.gn before GN generation.
$compilerGn = Join-Path $Src 'build\config\compiler\BUILD.gn'
if (-not (Test-Path $compilerGn)) {
    throw "missing Chromium compiler GN config: $compilerGn"
}

$compilerText = [System.IO.File]::ReadAllText($compilerGn)
$beforeCompiler = $compilerText

if ($compilerText.Contains('/std:c++17')) {
    $compilerText = $compilerText.Replace('/std:c++17', '/std:c++20')
}

if ($compilerText -ne $beforeCompiler) {
    $utf8NoBomAj = New-Object System.Text.UTF8Encoding($false)
    [System.IO.File]::WriteAllText($compilerGn, $compilerText, $utf8NoBomAj)
    '  patched: native MSVC C++ language mode /std:c++17 -> /std:c++20'
} elseif ($compilerText.Contains('/std:c++20')) {
    '  already patched: native MSVC uses /std:c++20'
} else {
    throw 'Could not locate /std:c++17 or /std:c++20 in build/config/compiler/BUILD.gn'
}

$verifyCompiler = [System.IO.File]::ReadAllText($compilerGn)
if ($verifyCompiler.Contains('/std:c++17')) {
    throw 'compiler BUILD.gn still contains /std:c++17 after ARM32 C++20 compatibility patch.'
}
if (-not $verifyCompiler.Contains('/std:c++20')) {
    throw 'compiler BUILD.gn does not contain /std:c++20 after ARM32 compatibility patch.'
}

'  verified native MSVC ARM32 WebRTC compiles as C++20'
'@

$videoCaptureLibyuvCompatChild = @'
# Phase 18.1al / 19.8c:
# The UWP fork calls a patched 19-argument libyuv::ConvertToI420 overload.
# Our bundled libyuv is stock and exposes the normal 16-argument API.
#
# Preserve the UWP stride information correctly:
# - NV12 uses public libyuv::NV12ToI420Rotate with the real Y/UV pointers
#   and strides supplied by MediaFrameReader.
# - every other format uses stock libyuv::ConvertToI420 with the three
#   fork-only stride arguments removed.
#
# Parse the ORIGINAL extended call so this patch reuses the exact variable
# names present in this fork instead of assuming upstream parameter names.
$videoCaptureImpl = Join-Path $Src 'modules\video_capture\video_capture_impl.cc'
if (-not (Test-Path $videoCaptureImpl)) {
    throw "missing video_capture_impl.cc: $videoCaptureImpl"
}

$vcText = [System.IO.File]::ReadAllText($videoCaptureImpl)
$beforeVc = $vcText

$callPattern = 'const\s+int\s+conversionResult\s*=\s*libyuv::ConvertToI420\s*\(([\s\S]*?)\)\s*;'
$match = [System.Text.RegularExpressions.Regex]::Match(
    $vcText, $callPattern,
    [System.Text.RegularExpressions.RegexOptions]::Singleline)

if ($match.Success) {
    $argsText = $match.Groups[1].Value

    # Strip // comments such as "No Cropping" before splitting arguments.
    $argsText = [System.Text.RegularExpressions.Regex]::Replace(
        $argsText, '//[^\r\n]*', '')

    $args = @(
        $argsText.Split(',') |
            ForEach-Object { $_.Trim() } |
            Where-Object { $_ -ne '' }
    )

    if ($args.Count -ne 19) {
        throw "Expected the UWP 19-argument ConvertToI420 call, found $($args.Count) arguments."
    }

    # UWP extended order:
    #  0 sample
    #  1 sample_size
    #  2 src_stride_y
    #  3 src_uv
    #  4 src_stride_uv
    #  5..10 dst planes/strides
    # 11 crop_x
    # 12 crop_y
    # 13 src_width
    # 14 src_height
    # 15 crop_width
    # 16 crop_height
    # 17 rotation
    # 18 fourcc
    $replacement = @"
const uint32_t source_fourcc = $($args[18]);
  int conversionResult;
  if (source_fourcc == libyuv::FOURCC_NV12) {
    // The WinRT capturer supplies real SoftwareBitmap plane strides and a
    // separate UV-plane pointer. Stock ConvertToI420 cannot express those,
    // but NV12ToI420Rotate can.
    const int inv_crop_height =
        ($($args[14]) < 0) ? -abs($($args[16])) : abs($($args[16]));
    conversionResult = libyuv::NV12ToI420Rotate(
        $($args[0]), $($args[2]), $($args[3]), $($args[4]),
        $($args[5]), $($args[6]), $($args[7]), $($args[8]),
        $($args[9]), $($args[10]), $($args[15]), inv_crop_height,
        $($args[17]));
  } else {
    conversionResult = libyuv::ConvertToI420(
        $($args[0]), $($args[1]), $($args[5]), $($args[6]),
        $($args[7]), $($args[8]), $($args[9]), $($args[10]),
        $($args[11]), $($args[12]), $($args[13]), $($args[14]),
        $($args[15]), $($args[16]), $($args[17]), source_fourcc);
  }
"@

    $vcText = $vcText.Substring(0, $match.Index) +
        $replacement +
        $vcText.Substring($match.Index + $match.Length)

    $utf8NoBomAl = New-Object System.Text.UTF8Encoding($false)
    [System.IO.File]::WriteAllText($videoCaptureImpl, $vcText, $utf8NoBomAl)

    '  patched: UWP 19-arg ConvertToI420 -> NV12 stride path + stock libyuv fallback'
} elseif ($vcText.Contains('source_fourcc == libyuv::FOURCC_NV12') -and
          $vcText.Contains('libyuv::NV12ToI420Rotate(')) {
    '  already patched: UWP video capture uses stock libyuv-compatible NV12 path'
} else {
    throw 'Could not locate the original UWP 19-argument libyuv::ConvertToI420 call.'
}

$verifyVc = [System.IO.File]::ReadAllText($videoCaptureImpl)
if ($verifyVc.Contains('const int conversionResult = libyuv::ConvertToI420(')) {
    throw 'video_capture_impl.cc still contains the fork-only 19-argument ConvertToI420 call.'
}
if (-not $verifyVc.Contains('libyuv::NV12ToI420Rotate(')) {
    throw 'video_capture_impl.cc does not contain the required NV12 stride-aware path.'
}
if (-not $verifyVc.Contains('source_fourcc == libyuv::FOURCC_NV12')) {
    throw 'video_capture_impl.cc stock-libyuv compatibility verification failed.'
}

'  verified video_capture_impl preserves WinRT NV12 strides without forking libyuv'
'@

$boringSslPkiStringCompatChild = @'
# Phase 18.1am / 19.8d:
# BoringSSL pki/string_util.h declares several std::string APIs but this fork's
# header does not include <string>.  The older include order happened to hide
# this; with the Release/C++20 path MSVC reports std::string as unknown.
$boringStringUtil = Join-Path $Src 'third_party\boringssl\src\pki\string_util.h'
if (-not (Test-Path $boringStringUtil)) {
    throw "missing BoringSSL string_util.h: $boringStringUtil"
}

$bsText = [System.IO.File]::ReadAllText($boringStringUtil)
$beforeBs = $bsText

if (-not [System.Text.RegularExpressions.Regex]::IsMatch(
        $bsText, '(?m)^\s*#\s*include\s*<string>\s*$')) {

    # Put <string> next to the other STL includes. Prefer inserting immediately
    # after <cstdint>; otherwise place it before the first local quoted include.
    if ([System.Text.RegularExpressions.Regex]::IsMatch(
            $bsText, '(?m)^(\s*#\s*include\s*<cstdint>\s*)$')) {
        $bsText = [System.Text.RegularExpressions.Regex]::Replace(
            $bsText,
            '(?m)^(\s*#\s*include\s*<cstdint>\s*)$',
            '$1' + "`r`n#include <string>",
            1)
    } else {
        $bsText = [System.Text.RegularExpressions.Regex]::Replace(
            $bsText,
            '(?m)^(\s*#\s*include\s*"[^"]+"\s*)$',
            "#include <string>`r`n" + '$1',
            1)
    }
}

if ($bsText -ne $beforeBs) {
    $utf8NoBomAm = New-Object System.Text.UTF8Encoding($false)
    [System.IO.File]::WriteAllText($boringStringUtil, $bsText, $utf8NoBomAm)
    '  patched: BoringSSL pki/string_util.h now includes <string>'
} elseif ([System.Text.RegularExpressions.Regex]::IsMatch(
            $bsText, '(?m)^\s*#\s*include\s*<string>\s*$')) {
    '  already patched: BoringSSL pki/string_util.h includes <string>'
} else {
    throw 'Could not add <string> to BoringSSL pki/string_util.h'
}

$verifyBs = [System.IO.File]::ReadAllText($boringStringUtil)
if (-not [System.Text.RegularExpressions.Regex]::IsMatch(
        $verifyBs, '(?m)^\s*#\s*include\s*<string>\s*$')) {
    throw 'BoringSSL pki/string_util.h still does not include <string>.'
}

'  verified BoringSSL PKI std::string declarations have their direct STL include'
'@

$finalToolWrapperCompatChild = @'
# Phase 18.1ai: robust localized MSVC/lib.exe output decoding.
$toolWrapper = Join-Path $Src 'build\toolchain\win\tool_wrapper.py'
if (-not (Test-Path $toolWrapper)) {
    throw "missing Chromium tool_wrapper.py: $toolWrapper"
}

$tw = [System.IO.File]::ReadAllText($toolWrapper)
$beforeTw = $tw

$tw = $tw.Replace(".decode('utf8')", ".decode('utf8', errors='replace')")
$tw = $tw.Replace('.decode("utf8")', '.decode("utf8", errors="replace")')
$tw = $tw.Replace(".decode('utf-8')", ".decode('utf-8', errors='replace')")
$tw = $tw.Replace('.decode("utf-8")', '.decode("utf-8", errors="replace")')

if ($tw -ne $beforeTw) {
    $utf8NoBomAi = New-Object System.Text.UTF8Encoding($false)
    [System.IO.File]::WriteAllText($toolWrapper, $tw, $utf8NoBomAi)
    '  patched: strict UTF-8 decodes in tool_wrapper.py now tolerate localized MSVC/lib.exe bytes'
} else {
    '  tool_wrapper.py strict UTF-8 decodes already patched or absent'
}

$verifyTw = [System.IO.File]::ReadAllText($toolWrapper)
if ($verifyTw.Contains(".decode('utf8')") -or
    $verifyTw.Contains('.decode("utf8")') -or
    $verifyTw.Contains(".decode('utf-8')") -or
    $verifyTw.Contains('.decode("utf-8")')) {
    throw 'tool_wrapper.py still contains a strict UTF-8 decode after phase18.1ai patch.'
}

'  verified link-wrapper cannot crash on localized lib.exe output with UnicodeDecodeError'
'@

$w10mRenderFixChild = @'
# Phase 20.0: permanent Windows 10 Mobile render fixes.
$utf8NoBom1911 = New-Object System.Text.UTF8Encoding($false)

$core = Join-Path $Src 'modules\audio_device\win\audio_device_core_win.cc'
if (-not (Test-Path $core)) {
    throw 'Phase20.0: audio_device_core_win.cc not found.'
}

$cc = [System.IO.File]::ReadAllText($core)

# Keep capture + render in the Communications audio category on W10M ARM32.
if ($cc -notmatch 'UNIGRAM_W10M_RENDER_COMMUNICATIONS') {
    $oldCategory = @"
      if constexpr (DEVICE_CLASS == DeviceClass::DeviceClass_AudioCapture) {
        properties.eCategory = AudioCategory_Communications;
      } else {
        properties.eCategory = AudioCategory_Other;
      }
"@

    $newCategory = @"
#if defined(WEBRTC_WIN) && defined(WEBRTC_ARCH_ARM)
      // UNIGRAM_W10M_RENDER_COMMUNICATIONS
      properties.eCategory = AudioCategory_Communications;
#else
      if constexpr (DEVICE_CLASS == DeviceClass::DeviceClass_AudioCapture) {
        properties.eCategory = AudioCategory_Communications;
      } else {
        properties.eCategory = AudioCategory_Other;
      }
#endif
"@

    if (-not $cc.Contains($oldCategory)) {
        throw 'Phase20.0: AudioClientProperties category block not found.'
    }

    $cc = $cc.Replace($oldCategory, $newCategory)
    '  patched: W10M render uses AudioCategory_Communications'
}

# Keep exactly one GetPlayoutData() call per render packet.
if ($cc -notmatch 'UNIGRAM_W10M_SINGLE_GETPLAYOUTDATA') {
    $oldPlayout = @"
            // Get the actual (stored) data
            nSamples = _pAudioBuffer->GetPlayoutData((int8_t*)pData);

            if (_resamplerBuffer.empty()) {
              nSamples = _pAudioBuffer->GetPlayoutData((int8_t*)pData);
            } else {
              int16_t* buffer = new int16_t[_blockSize * _channels];
              nSamples = _pAudioBuffer->GetPlayoutData(_resamplerBuffer.data());

              _resampler.Resample(_resamplerBuffer.data(),
                                  _blockSize * _channels, (int16_t*)pData,
                                  _deviceBlockSize * _channels);
            }
"@

    $newPlayout = @"
            // UNIGRAM_W10M_SINGLE_GETPLAYOUTDATA
            if (_resamplerBuffer.empty()) {
              nSamples = _pAudioBuffer->GetPlayoutData((int8_t*)pData);
            } else {
              nSamples = _pAudioBuffer->GetPlayoutData(_resamplerBuffer.data());

              _resampler.Resample(_resamplerBuffer.data(),
                                  _blockSize * _channels, (int16_t*)pData,
                                  _deviceBlockSize * _channels);
            }
"@

    if (-not $cc.Contains($oldPlayout)) {
        throw 'Phase20.0: duplicate GetPlayoutData block not found.'
    }

    $cc = $cc.Replace($oldPlayout, $newPlayout)
    '  patched: one GetPlayoutData call per render packet'
}

[System.IO.File]::WriteAllText($core, $cc, $utf8NoBom1911)

$verify = [System.IO.File]::ReadAllText($core)
if ($verify -notmatch 'UNIGRAM_W10M_RENDER_COMMUNICATIONS' -or
    $verify -notmatch 'UNIGRAM_W10M_SINGLE_GETPLAYOUTDATA') {
    throw 'Phase20.0: permanent W10M render fix verification failed.'
}

'  verified permanent W10M render fixes'
'@

$vsMarker = '$vs = Get-VisualStudio'
if (-not $text.Contains($vsMarker)) {
    throw 'Could not locate Get-VisualStudio marker in deps WebRTC build script for ARM32 compatibility injection.'
}
$text = $text.Replace($vsMarker, $rustCompatChild + "`r`n" + $sdkCompatChild + "`r`n" + $ntddiCompatChild + "`r`n" + $copyDllCompatChild + "`r`n" + $armAudioCFallbackChild + "`r`n" + $armInlineAsmFallbackChild + "`r`n" + $armLegacyGccAsmFallbackChild + "`r`n" + $denormalFallbackChild + "`r`n" + $msvcArm32BatchChild + "`r`n" + $boringSslArm32NoAsmChild + "`r`n" + $audioOnlyCodecPruneChild + "`r`n" + $msvcArm32PortableSimdChild + "`r`n" + $libvpxAudioOnlyVerifyChild + "`r`n" + $libvpxWrapperStubChild + "`r`n" + $portableAudioThirdPartyChild + "`r`n" + $msvcCxx20CompatChild + "`r`n" + $videoCaptureLibyuvCompatChild + "`r`n" + $boringSslPkiStringCompatChild + "`r`n" + $finalToolWrapperCompatChild + "`r`n" + $w10mRenderFixChild + "`r`n" + $vsMarker)

Set-Content -Path $generated -Value $text -Encoding UTF8

$logDir = 'C:\Projects\UnigramMobile\Amugram\_chat_archives'
New-Item -ItemType Directory -Force -Path $logDir | Out-Null
$stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
$log = Join-Path $logDir "phase18.1-webrtc-arm32-$Configuration-$stamp.log"

Write-Host "`nThe next stage can download/sync roughly 20 GB and take a long time." -ForegroundColor Yellow
Write-Host "Log: $log" -ForegroundColor Yellow

$args = @(
    '-NoProfile',
    '-ExecutionPolicy', 'Bypass',
    '-File', $generated,
    '-Root', $WebRtcRoot,
    '-Arch', 'arm',
    '-Configuration', $Configuration
)
if ($SkipAcquire) { $args += '-SkipAcquire' }

# Windows PowerShell 5.1 wraps native stderr written by child programs (for example git's
# harmless "Previous HEAD position..." status message) as ErrorRecord objects. With the
# script-wide ErrorActionPreference=Stop that can abort this wrapper even when the child
# build script itself is still healthy. Temporarily allow native stderr through and use the
# child process exit code as the real success/failure signal.
$previousErrorActionPreference = $ErrorActionPreference
$previousHome = $env:HOME
$previousUserProfile = $env:USERPROFILE
$previousGitConfigGlobal = $env:GIT_CONFIG_GLOBAL
$previousDepotToolsWinToolchain = $env:DEPOT_TOOLS_WIN_TOOLCHAIN
$previousLocalAppData = $env:LOCALAPPDATA
$previousAppData = $env:APPDATA
$previousTemp = $env:TEMP
$previousTmp = $env:TMP
$previousPythonUtf8 = $env:PYTHONUTF8
$previousPythonIoEncoding = $env:PYTHONIOENCODING

$ErrorActionPreference = 'Continue'
try {
    # These variables are inherited by powershell.exe, Python, depot_tools, gclient and git.
    $env:HOME = $toolHome
    $env:USERPROFILE = $toolHome
    $env:GIT_CONFIG_GLOBAL = $toolGitConfig
    # Use the locally installed Visual Studio toolchain instead of Chromium's managed one.
    $env:DEPOT_TOOLS_WIN_TOOLCHAIN = '0'

    # vpython/CIPD does not rely only on USERPROFILE. On Windows it also uses
    # LOCALAPPDATA/APPDATA for its package cache and virtualenv roots. If those still point
    # at a Cyrillic profile, old Chromium Python tooling can turn the path into U+FFFD and
    # fail before GN is reached. Keep every writable tool/cache path ASCII-only.
    $toolLocal = Join-Path $toolHome 'AppData\Local'
    $toolRoaming = Join-Path $toolHome 'AppData\Roaming'
    $toolTemp = Join-Path $toolHome 'Temp'
    New-Item -ItemType Directory -Force -Path $toolLocal, $toolRoaming, $toolTemp | Out-Null
    $env:LOCALAPPDATA = $toolLocal
    $env:APPDATA = $toolRoaming
    $env:TEMP = $toolTemp
    $env:TMP = $toolTemp

    # Hooks such as download_from_google_storage.py print subprocess output. Force UTF-8 so
    # cp1251 cannot crash on characters emitted by modern CIPD/vpython tools.
    $env:PYTHONUTF8 = '1'
    $env:PYTHONIOENCODING = 'utf-8'

    Write-Host "Tool LOCALAPPDATA: $toolLocal"
    Write-Host "Tool TEMP:         $toolTemp"

    # Previous failed probe runs intentionally patch several tracked WebRTC/Chromium files.
    # If a run stops after patching but before the next gclient sync, those edits remain in
    # nested DEPS repositories and gclient refuses to continue with "You have uncommitted
    # changes". This checkout lives only under C:\\webrtc for the Phase 18 probe, so reset
    # only the repositories touched by our/Amugram's build patches before each retry. The
    # generated child script will sync them and re-apply every required patch afterwards.
    $reposToReset = @(
        (Join-Path $WebRtcRoot 'src'),
        (Join-Path $WebRtcRoot 'src\build'),

        # Chromium's third_party tree contains a mixture of files owned by the parent
        # src checkout and independent DEPS git checkouts. Our compatibility patches
        # intentionally touch both kinds, so reset every nested repo we modify before
        # gclient sync. Otherwise gclient stops at the first dirty DEPS checkout.
        (Join-Path $WebRtcRoot 'src\third_party'),

        # BoringSSL source checkout gets the local stdalign/atomics compatibility work.
        (Join-Path $WebRtcRoot 'src\third_party\boringssl\src'),

        # Amugram's third_party/fix.patch and our audio-first codec work can leave these
        # independent DEPS checkouts dirty between retries.
        (Join-Path $WebRtcRoot 'src\third_party\crc32c'),
        (Join-Path $WebRtcRoot 'src\third_party\libaom'),
        (Join-Path $WebRtcRoot 'src\third_party\libvpx'),
        (Join-Path $WebRtcRoot 'src\third_party\opus'),
        (Join-Path $WebRtcRoot 'src\third_party\pffft'),

        # Phase 18.1ac edits libjpeg_turbo/BUILD.gn. This is an independent DEPS repo;
        # phase18.1ad failed at gclient sync because it was not in the reset list.
        (Join-Path $WebRtcRoot 'src\third_party\libjpeg_turbo'),

        # Existing Amugram libyuv patch.
        (Join-Path $WebRtcRoot 'src\third_party\libyuv')
    )
    foreach ($repo in $reposToReset) {
        if ((Test-Path $repo) -and (Test-Path (Join-Path $repo '.git'))) {
            $dirty = @(& git -C $repo status --porcelain --untracked-files=no)
            if ($LASTEXITCODE -ne 0) {
                throw "Failed to inspect stale build patches in $repo (exit $LASTEXITCODE)"
            }

            if ($dirty.Count -gt 0) {
                Write-Host "Resetting stale build patches: $repo"
                & git -C $repo reset --hard HEAD
                if ($LASTEXITCODE -ne 0) {
                    throw "Failed to reset stale build patches in $repo (exit $LASTEXITCODE)"
                }
            } else {
                Write-Host "Nested checkout clean: $repo"
            }
        }
    }

    # This file is intentionally generated by our BoringSSL compatibility stage and may
    # be untracked, so git reset --hard does not remove it. Delete only this known shim
    # before sync; the child build script recreates it after gclient finishes.
    $staleStdalignShim = Join-Path $WebRtcRoot 'src\third_party\boringssl\src\include\stdalign.h'
    if (Test-Path $staleStdalignShim) {
        $shimText = [System.IO.File]::ReadAllText($staleStdalignShim)
        if ($shimText -match 'UNIGRAM_WEBRTC_MSVC_STDALIGN_H_') {
            Remove-Item -Force $staleStdalignShim
            Write-Host "Removed stale generated compatibility shim: $staleStdalignShim"
        }
    }

    & powershell.exe @args 2>&1 | Tee-Object -FilePath $log
    $code = $LASTEXITCODE
}
finally {
    $ErrorActionPreference = $previousErrorActionPreference
    $env:HOME = $previousHome
    $env:USERPROFILE = $previousUserProfile
    $env:GIT_CONFIG_GLOBAL = $previousGitConfigGlobal
    $env:DEPOT_TOOLS_WIN_TOOLCHAIN = $previousDepotToolsWinToolchain
    $env:LOCALAPPDATA = $previousLocalAppData
    $env:APPDATA = $previousAppData
    $env:TEMP = $previousTemp
    $env:TMP = $previousTmp
    $env:PYTHONUTF8 = $previousPythonUtf8
    $env:PYTHONIOENCODING = $previousPythonIoEncoding
}
if ($code -ne 0) {
    Write-Host "`nARM32 WebRTC build FAILED (exit $code)." -ForegroundColor Red
    Write-Host "Send me this log: $log" -ForegroundColor Yellow
    exit $code
}

$lib = Join-Path $WebRtcRoot "src\out\msvc\uwp\$Configuration\arm\obj\webrtc.lib"
if (!(Test-Path $lib)) {
    throw "Build returned success but webrtc.lib was not found at $lib"
}

$size = [math]::Round((Get-Item $lib).Length / 1MB, 1)
Write-Host "`nARM32 WebRTC library built successfully:" -ForegroundColor Green
Write-Host "$lib ($size MB)"
Write-Host "`nSend me the log plus this exact result. Next phase will wire this library into Telegram.Native.Calls ARM32."
