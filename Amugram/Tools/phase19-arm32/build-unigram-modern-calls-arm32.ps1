param(
    [string]$Root = "C:\Projects\UnigramMobile\Amugram"
)

$ErrorActionPreference = "Stop"

function Fail([string]$Message) {
    throw $Message
}

$sln = Join-Path $Root "Amugram.sln"
$nativeProject = Join-Path $Root "Telegram.Native.Calls\Telegram.Native.Calls.vcxproj"
$nativeScript = Join-Path $Root "Tools\phase19-arm32\build-native-calls-arm32.ps1"

if (!(Test-Path $sln)) { Fail "Missing solution: $sln" }
if (!(Test-Path $nativeProject)) { Fail "Missing Telegram.Native.Calls project: $nativeProject" }
if (!(Test-Path $nativeScript)) { Fail "Missing phase19 native build script: $nativeScript" }

$archiveDir = Join-Path $Root "_chat_archives"
New-Item -ItemType Directory -Force -Path $archiveDir | Out-Null
$stamp = Get-Date -Format "yyyyMMdd-HHmmss"
$nativeLog = Join-Path $archiveDir "phase19.1-native-prereq-$stamp.log"
$appLog = Join-Path $archiveDir "phase19.1-unigram-arm32-$stamp.log"

Write-Host "Phase 20.0 - optimized ARM32 WebRTC/tgcalls runtime"
Write-Host ""

Write-Host "[1/2] Verifying/rebuilding Telegram.Native.Calls ARM32..."
& powershell.exe -NoProfile -ExecutionPolicy Bypass -File $nativeScript 2>&1 | Tee-Object -FilePath $nativeLog
if ($LASTEXITCODE -ne 0) {
    Write-Host "Native prerequisite failed. Send:"
    Write-Host $nativeLog
    exit $LASTEXITCODE
}

# Old C# UWP/MSBuild does not automatically expose the C++/WinRT merged WinMD.
# The app therefore consumes a stable mirror under Telegram.Native.Calls\ARM\...
# Direct native builds already write there. During a solution build, the native
# vcxproj refreshes that mirror only AFTER its own Build completes, which avoids
# the CppWinRT merged-WinMD file lock seen when Amugram referenced the live
# $(SolutionDir)\ARM\Debug\... output directly.
$nativeManagedWinmd = Join-Path $Root "Telegram.Native.Calls\ARM\Debug\Telegram.Native.Calls\Merged\Telegram.Native.Calls.winmd"
$nativeManagedDll = Join-Path $Root "Telegram.Native.Calls\ARM\Debug\Telegram.Native.Calls\Telegram.Native.Calls.dll"

if (!(Test-Path $nativeManagedWinmd)) {
    Fail "Telegram.Native.Calls WinMD for managed compilation was not produced: $nativeManagedWinmd"
}
if (!(Test-Path $nativeManagedDll)) {
    Fail "Telegram.Native.Calls DLL for app packaging was not produced: $nativeManagedDll"
}

Write-Host "Managed WinRT reference:"
Write-Host "  WinMD: $nativeManagedWinmd"
Write-Host "  DLL:   $nativeManagedDll"

$vswhere = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
if (!(Test-Path $vswhere)) { Fail "vswhere.exe was not found." }

$vs = & $vswhere -latest -products * -requires Microsoft.Component.MSBuild -property installationPath
if (!$vs) { Fail "Visual Studio with MSBuild was not found." }

$msbuild = Join-Path $vs "MSBuild\Current\Bin\MSBuild.exe"
if (!(Test-Path $msbuild)) { Fail "MSBuild was not found: $msbuild" }

Write-Host ""
Write-Host "[2/2] Building Amugram Debug|ARM..."
Write-Host "Log: $appLog"

$args = @(
    $sln,
    "/p:Configuration=Debug",
    "/p:Platform=ARM",
    "/m",
    "/v:minimal",
    "/nologo"
)

# The existing working Unigram.Native still calls FFmpeg 4.4 av_init_packet().
# UWP C++ enables SDL checks in the toolchain, and that can promote C4996 after
# options from the CL environment variable have already been prepended.
#
# MSVC has two option environment variables:
#   CL    -> prepended to the compiler command line
#   _CL_  -> appended to the compiler command line
#
# Phase 19.1a used CL=/wd4996, but the actual build log proves C4996 was still
# promoted later by the project/toolchain. Use _CL_ so /wd4996 is applied LAST.
# This changes build diagnostics only; VideoAnimation.cpp / FFmpeg are untouched.
$oldCLAppend = $env:_CL_
try {
    if ([string]::IsNullOrWhiteSpace($oldCLAppend)) {
        $env:_CL_ = "/wd4996"
    } elseif ($oldCLAppend -notmatch '(^|\s)/wd4996(\s|$)') {
        $env:_CL_ = "$oldCLAppend /wd4996"
    }

    Write-Host "Step 2 compatibility: _CL_=$env:_CL_"
    & $msbuild @args 2>&1 | Tee-Object -FilePath $appLog
    $exit = $LASTEXITCODE
}
finally {
    $env:_CL_ = $oldCLAppend
}

Write-Host ""
if ($exit -ne 0) {
    Write-Host "Amugram ARM build failed with exit code $exit"
    Write-Host "Send me:"
    Write-Host $appLog
    exit $exit
}

Write-Host "Phase 19.2 build succeeded."
Write-Host "Runtime trace after a call attempt:"
Write-Host "ApplicationData LocalFolder\<SessionId>\tgcalls-managed.log"
Write-Host "ApplicationData LocalFolder\tgcalls.txt  (native microphone diagnostics)"
Write-Host ""
Write-Host "Test order:"
Write-Host "1. outgoing call"
Write-Host "2. incoming call"
Write-Host "3. accept"
Write-Host "4. wait for Established"
Write-Host "5. verify audio both directions"
Write-Host "6. mute"
Write-Host "7. speaker/earpiece/Bluetooth"
Write-Host "8. hang up and place a second call"
