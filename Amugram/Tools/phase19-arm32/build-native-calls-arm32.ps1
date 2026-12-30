param(
    [string]$Root = "C:\Projects\UnigramMobile\Amugram",
    [string]$WebRtcSrc = "C:\webrtc\src"
)

$ErrorActionPreference = "Stop"
$project = Join-Path $Root "Telegram.Native.Calls\Telegram.Native.Calls.vcxproj"
$webrtc = Join-Path $WebRtcSrc "out\msvc\uwp\Release\arm\obj\webrtc.lib"
$archiveDir = Join-Path $Root "_chat_archives"
New-Item -ItemType Directory -Force -Path $archiveDir | Out-Null
$stamp = Get-Date -Format "yyyyMMdd-HHmmss"
$log = Join-Path $archiveDir "phase19.0-native-calls-arm32-$stamp.log"

function Fail([string]$Message) { throw $Message }
if (!(Test-Path $project)) { Fail "Missing project: $project" }

# Phase 22.0j:
# Keep group calls isolated from the stable 1:1 call DLL surface on ARM32.
# Phase22.6u keeps the stable group audio/camera projection and adds only the
# narrow native video-output surface needed for local preview + one incoming
# group-video stream. Broadcast and screen sharing still stay out of ARM32.
$phase22RequiredArmMidls = @(
    "GroupNetworkStateChangedEventArgs.idl",
    "GroupAudioLevelUpdatedEventArgs.idl",
    "FrameReceivedEventArgs.idl",
    "VoipVideoCaptureArm.idl",
    "VoipVideoOutputSinkArm.idl",
    "VoipVideoChannelInfo.idl",
    "VoipVideoSourceGroup.idl",
    "VoipGroupDescriptorAudio.idl",
    "VoipGroupManagerAudio.idl"
)

$projectXml = [System.IO.File]::ReadAllText($project)
foreach ($midl in $phase22RequiredArmMidls) {
    if ($projectXml -notmatch ('<Midl\s+Include="' + [regex]::Escape($midl) + '"')) {
        Fail "Phase22 ARM audio group-call MIDL item is missing from vcxproj: $midl"
    }
}

$phase22NonArmOnlyMidls = @(
    "BroadcastPartRequestedEventArgs.idl",
    "BroadcastTimeRequestedEventArgs.idl",
    "MediaChannelDescriptionsRequestedEventArgs.idl",
    "VoipGroupDescriptor.idl",
    "VoipGroupManager.idl",
    "VoipScreenCapture.idl",
    "VoipVideoCapture.idl",
    "VoipVideoOutputSink.idl"
)

foreach ($midl in $phase22NonArmOnlyMidls) {
    $expected = '<Midl Include="' + $midl + '" Condition="''$(Platform)''!=''ARM''" />'
    if ($projectXml -notlike ("*" + $expected + "*")) {
        Fail "Phase22 ARM isolation is missing for MIDL: $midl"
    }
}

$codecShim = Join-Path $Root "Telegram.Native.Calls\Arm32VideoCodecLinkStubs.cpp"
if (!(Test-Path $codecShim)) { Fail "Phase22.6d ARM32 video codec linker shim is missing: $codecShim" }
if ($projectXml -notmatch '<ClCompile\s+Include="Arm32VideoCodecLinkStubs\.cpp"\s+Condition="''\$\(Platform\)''==''ARM''"') {
    Fail "Phase22.6d ARM32 video codec linker shim is not included in vcxproj."
}

# Phase22.6l: W10M autofocus lives inside WebRTC's MediaCapture owner.
# Patch it once and incrementally rebuild obj\webrtc.lib before linking the
# native call DLL. The user still runs one top-level build command.
$cameraBackendPatch = Join-Path $Root "Tools\phase22.6y\patch-webrtc-camera.ps1"
if (!(Test-Path $cameraBackendPatch)) { Fail "Phase22.6w WebRTC camera/H264 patcher is missing: $cameraBackendPatch" }
Write-Host "Phase22.6u: stable camera switching + non-blocking focus + MF H264 rate plumbing..."
& powershell.exe -NoProfile -ExecutionPolicy Bypass -File $cameraBackendPatch -WebRtcSrc $WebRtcSrc
if ($LASTEXITCODE -ne 0) {
    Write-Host "Phase22.6u WebRTC capture/H264 backend rebuild failed with exit code $LASTEXITCODE"
    exit $LASTEXITCODE
}

Write-Host "Verified Phase22.6u group-call audio + camera + video-output surface for ARM32."
Write-Host "Verified Phase22.6d H264-only linker shim for the optimized ARM32 WebRTC archive."
Write-Host "Verified Phase22 screen-share/broadcast projection remains outside ARM32."

# Phase 19.0a: Python's "utf-8-sig" codec name is not a valid XML encoding
# identifier for MSBuild. Keep the BOM if present, but normalize declarations
# in the project/property sheet to the standard "utf-8" name.
foreach ($xmlFile in @(
    $project,
    (Join-Path $Root "Telegram.Native.Calls\PropertySheet.props")
)) {
    if (Test-Path $xmlFile) {
        $bytes = [System.IO.File]::ReadAllBytes($xmlFile)
        $hasBom = $bytes.Length -ge 3 -and $bytes[0] -eq 0xEF -and $bytes[1] -eq 0xBB -and $bytes[2] -eq 0xBF
        $utf8 = New-Object System.Text.UTF8Encoding($false)
        $content = if ($hasBom) {
            $utf8.GetString($bytes, 3, $bytes.Length - 3)
        } else {
            $utf8.GetString($bytes)
        }

        if ($content -match 'encoding\s*=\s*["'']utf-8-sig["'']') {
            $content = $content -replace 'encoding\s*=\s*(["''])utf-8-sig\1', 'encoding="utf-8"'
            $outEncoding = New-Object System.Text.UTF8Encoding($hasBom)
            [System.IO.File]::WriteAllText($xmlFile, $content, $outEncoding)
            Write-Host "Normalized XML encoding declaration: $xmlFile"
        }
    }
}
# Phase 19.0b: C++/WinRT 3.x no longer supports _M_ARM in generated base.h.
# Pin the project to the ARM32-capable 2.0.190620.2 package and remove stale
# generated projections/intermediates before MSBuild so no 3.x base.h survives.
$cppWinRtVersion = "2.0.190620.2"

# Phase 19.0e:
# Keep generator and runtime headers on the SAME historical C++/WinRT build.
# SDK 10.0.19041.0 ships C++/WinRT v2.0.190620.2; the matching NuGet package exists
# and supports the legacy UWP ARM32 projection. Do not mix this with 2025/2026
# generated headers.
$stagedMixedHeaders = Join-Path $Root "Telegram.Native.Calls\Arm32SdkCppWinRT"
if (Test-Path $stagedMixedHeaders) {
    Remove-Item -Recurse -Force $stagedMixedHeaders
    Write-Host "Removed mixed-version SDK header bridge: $stagedMixedHeaders"
}

$packagesConfig = Join-Path $Root "Telegram.Native.Calls\packages.config"
if (!(Test-Path $packagesConfig)) { Fail "Missing packages.config: $packagesConfig" }

$packagesText = [System.IO.File]::ReadAllText($packagesConfig)
if ($packagesText -notmatch ('Microsoft\.Windows\.CppWinRT"\s+version="' + [regex]::Escape($cppWinRtVersion) + '"')) {
    Fail "Telegram.Native.Calls must use Microsoft.Windows.CppWinRT $cppWinRtVersion for ARM32."
}

$stalePaths = @(
    (Join-Path $Root "Telegram.Native.Calls\Generated Files"),
    (Join-Path $Root "Telegram.Native.Calls\Telegram.FDD3C45D\ARM\Debug"),
    (Join-Path $Root "Telegram.Native.Calls\ARM\Debug"),

    # Phase 22.0l:
    # Old C++/WinRT writes MIDL per-file WinMDs under the solution-level
    # ARM\Debug\Telegram.Native.Calls\Unmerged directory, not only below
    # the native project folder. If this directory survives between builds,
    # mdmerge sees both the old full VoipGroup*.winmd files and the new
    # audio-only Phase22 projections and reports duplicate WinRT types.
    (Join-Path $Root "ARM\Debug\Telegram.Native.Calls")
)
foreach ($stale in $stalePaths) {
    if (Test-Path $stale) {
        Remove-Item -Recurse -Force $stale
        Write-Host "Removed stale C++/WinRT build output: $stale"
    }
}

if (!(Test-Path $webrtc)) { Fail "Missing optimized ARM32 WebRTC library: $webrtc" }
if (!(Test-Path (Join-Path $WebRtcSrc "api"))) { Fail "Missing WebRTC headers: $WebRtcSrc" }
if (!(Test-Path (Join-Path $WebRtcSrc "third_party\zlib\zlib.h"))) { Fail "Missing WebRTC zlib source tree." }

$vswhere = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
if (!(Test-Path $vswhere)) { Fail "vswhere.exe was not found." }
$vs = & $vswhere -latest -products * -requires Microsoft.Component.MSBuild -property installationPath
if (!$vs) { Fail "Visual Studio/MSBuild was not found." }
$msbuild = Join-Path $vs "MSBuild\Current\Bin\MSBuild.exe"
if (!(Test-Path $msbuild)) { Fail "MSBuild.exe was not found: $msbuild" }

Write-Host "Phase 22.6r - Telegram.Native.Calls ARM32 stable camera switch + low-latency H264"
Write-Host "Project: $project"
Write-Host "WebRTC:  $webrtc"
Write-Host "MSBuild: $msbuild"
Write-Host "ARM C++/WinRT: matched v2.0.190620.2 generator/runtime + /await + wait_for forward declaration"
Write-Host "Log:     $log"
Write-Host "ARM linker aliases:"
Write-Host "  __tls_used -> _tls_used"
Write-Host "  _p_thread_callback_boringssl -> p_thread_callback_boringssl"
Write-Host ""

$args = @(
    $project,
    "/restore",
    "/p:RestorePackagesConfig=true",
    "/p:RestoreRepositoryPath=$Root\packages",
    "/p:Configuration=Debug",
    "/p:Platform=ARM",
    "/p:WebRtcSrc=$WebRtcSrc",
    "/p:WebRtcOut=$WebRtcSrc\out\msvc\uwp\Release\arm",
    "/m",
    "/v:minimal",
    "/nologo"
)

& $msbuild @args 2>&1 | Tee-Object -FilePath $log
$exit = $LASTEXITCODE
Write-Host ""
if ($exit -ne 0) {
    Write-Host "Telegram.Native.Calls ARM32 build failed with exit code $exit"
    Write-Host "Send me this log:"
    Write-Host $log
    exit $exit
}

$dll = Get-ChildItem -Path (Join-Path $Root "Telegram.Native.Calls") -Filter "Telegram.Native.Calls.dll" -Recurse -ErrorAction SilentlyContinue |
    Where-Object { $_.FullName -match "ARM" -and $_.FullName -match "Debug" } |
    Select-Object -First 1 -ExpandProperty FullName

Write-Host "Telegram.Native.Calls ARM32 native build succeeded."
if ($dll) { Write-Host "DLL: $dll" }
Write-Host "Send me the log so I can verify link inputs before Phase 19.1 app wiring."
