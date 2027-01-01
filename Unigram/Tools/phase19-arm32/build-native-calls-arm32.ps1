param(
    [string]$Root = "C:\Projects\UnigramMobile\Unigram",
    [string]$WebRtcSrc = "C:\webrtc\src"
)

$ErrorActionPreference = "Stop"
$project = Join-Path $Root "Telegram.Native.Calls\Telegram.Native.Calls.vcxproj"
$webrtc = Join-Path $WebRtcSrc "out\msvc\uwp\Debug\arm\obj\webrtc.lib"
$archiveDir = Join-Path $Root "_chat_archives"
New-Item -ItemType Directory -Force -Path $archiveDir | Out-Null
$stamp = Get-Date -Format "yyyyMMdd-HHmmss"
$log = Join-Path $archiveDir "phase19.0-native-calls-arm32-$stamp.log"

function Fail([string]$Message) { throw $Message }
if (!(Test-Path $project)) { Fail "Missing project: $project" }

# Phase 19.0f:
# C++/WinRT 2.0.190620.2 does not honor ExcludedFromBuild on MIDL the same way
# the modern package does. If an excluded MIDL remains as a project item, its
# targets still try to copy the corresponding Unmerged\*.winmd and fail with
# MSB3030. The audio-only project therefore removes those MIDL items entirely.
$phase19RemovedMidls = @(
    "BroadcastPartRequestedEventArgs.idl",
    "BroadcastTimeRequestedEventArgs.idl",
    "FrameReceivedEventArgs.idl",
    "GroupNetworkStateChangedEventArgs.idl",
    "MediaChannelDescriptionsRequestedEventArgs.idl",
    "VoipGroupDescriptor.idl",
    "VoipGroupManager.idl",
    "VoipScreenCapture.idl",
    "VoipVideoCapture.idl",
    "VoipVideoChannelInfo.idl",
    "VoipVideoOutputSink.idl",
    "VoipVideoSourceGroup.idl"
)

$projectXml = [System.IO.File]::ReadAllText($project)
foreach ($midl in $phase19RemovedMidls) {
    if ($projectXml -match ('<Midl\s+Include="' + [regex]::Escape($midl) + '"')) {
        Fail "Audio-only MIDL item is still present in vcxproj: $midl"
    }
}
Write-Host "Verified audio-only MIDL project surface: old C++/WinRT will not expect group/video WinMD outputs."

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
    (Join-Path $Root "Telegram.Native.Calls\ARM\Debug")
)
foreach ($stale in $stalePaths) {
    if (Test-Path $stale) {
        Remove-Item -Recurse -Force $stale
        Write-Host "Removed stale C++/WinRT build output: $stale"
    }
}

if (!(Test-Path $webrtc)) { Fail "Missing Phase 18 WebRTC library: $webrtc" }
if (!(Test-Path (Join-Path $WebRtcSrc "api"))) { Fail "Missing WebRTC headers: $WebRtcSrc" }
if (!(Test-Path (Join-Path $WebRtcSrc "third_party\zlib\zlib.h"))) { Fail "Missing WebRTC zlib source tree." }

$vswhere = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
if (!(Test-Path $vswhere)) { Fail "vswhere.exe was not found." }
$vs = & $vswhere -latest -products * -requires Microsoft.Component.MSBuild -property installationPath
if (!$vs) { Fail "Visual Studio/MSBuild was not found." }
$msbuild = Join-Path $vs "MSBuild\Current\Bin\MSBuild.exe"
if (!(Test-Path $msbuild)) { Fail "MSBuild.exe was not found: $msbuild" }

Write-Host "Phase 19.0h - Telegram.Native.Calls ARM32 BoringSSL TLS symbol aliases"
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
