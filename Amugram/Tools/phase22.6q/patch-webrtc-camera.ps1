param(
    [string]$WebRtcSrc = "C:\webrtc\src"
)

$ErrorActionPreference = "Stop"
$source = Join-Path $WebRtcSrc "modules\video_capture\windows\video_capture_winrt.cc"
$outDir = Join-Path $WebRtcSrc "out\msvc\uwp\Release\arm"
$library = Join-Path $outDir "obj\webrtc.lib"
$checkoutRoot = Split-Path $WebRtcSrc -Parent
$marker = "PHASE22_6Q_W10M_STABLE_AUTOFOCUS"

function Fail([string]$Message) { throw $Message }
if (!(Test-Path $source)) { Fail "Missing WinRT camera backend: $source" }
if (!(Test-Path $outDir)) { Fail "Missing optimized ARM32 WebRTC output: $outDir" }

# Phase22.6m: do not assume depot_tools lives at C:\webrtc\depot_tools or
# that depot_tools has already materialized a top-level ninja.exe. Chromium/WebRTC
# checkouts commonly expose autoninja.bat instead, and depot_tools may live at
# C:\depot_tools or another PATH location. Resolve a usable runner robustly.
$runner = $null
$runnerKind = $null
$depotCandidates = New-Object System.Collections.Generic.List[string]

if ($env:DEPOT_TOOLS -and (Test-Path $env:DEPOT_TOOLS)) {
    $depotCandidates.Add($env:DEPOT_TOOLS)
}
foreach ($candidate in @(
    (Join-Path $checkoutRoot "depot_tools"),
    (Join-Path (Split-Path $checkoutRoot -Parent) "depot_tools"),
    "C:\depot_tools",
    "C:\Projects\depot_tools",
    "C:\Projects\UnigramDeps\depot_tools"
)) {
    if ($candidate -and (Test-Path $candidate) -and -not $depotCandidates.Contains($candidate)) {
        $depotCandidates.Add($candidate)
    }
}

# Prefer autoninja because it is the supported depot_tools entry point and can
# bootstrap/select the Ninja binary used by this checkout.
foreach ($name in @("autoninja.bat", "autoninja.cmd", "autoninja")) {
    $cmd = Get-Command $name -ErrorAction SilentlyContinue
    if ($cmd -and $cmd.Source) {
        $runner = $cmd.Source
        $runnerKind = "autoninja"
        break
    }
}

if (!$runner) {
    foreach ($dir in $depotCandidates) {
        foreach ($name in @("autoninja.bat", "autoninja.cmd")) {
            $candidate = Join-Path $dir $name
            if (Test-Path $candidate) {
                $runner = $candidate
                $runnerKind = "autoninja"
                break
            }
        }
        if ($runner) { break }
    }
}

# Fall back to a direct Ninja binary/wrapper if autoninja is not available.
if (!$runner) {
    foreach ($name in @("ninja.exe", "ninja.bat", "ninja.cmd", "ninja")) {
        $cmd = Get-Command $name -ErrorAction SilentlyContinue
        if ($cmd -and $cmd.Source) {
            $runner = $cmd.Source
            $runnerKind = "ninja"
            break
        }
    }
}

if (!$runner) {
    $directCandidates = New-Object System.Collections.Generic.List[string]
    foreach ($dir in $depotCandidates) {
        foreach ($relative in @(
            "ninja.exe",
            "ninja.bat",
            ".cipd_bin\ninja.exe",
            "bootstrap\win_tools\ninja.exe"
        )) {
            $directCandidates.Add((Join-Path $dir $relative))
        }
    }
    foreach ($candidate in @(
        (Join-Path $WebRtcSrc "third_party\ninja\ninja.exe"),
        (Join-Path $WebRtcSrc "buildtools\win\ninja.exe")
    )) {
        $directCandidates.Add($candidate)
    }
    foreach ($candidate in $directCandidates) {
        if (Test-Path $candidate) {
            $runner = $candidate
            $runnerKind = "ninja"
            break
        }
    }
}

# Last bounded fallback: depot_tools may keep Ninja under a versioned bootstrap
# directory. Search only known depot_tools roots, never the whole disk.
if (!$runner) {
    foreach ($dir in $depotCandidates) {
        $found = Get-ChildItem -Path $dir -Filter "ninja.exe" -File -Recurse -ErrorAction SilentlyContinue |
            Select-Object -First 1 -ExpandProperty FullName
        if ($found) {
            $runner = $found
            $runnerKind = "ninja"
            break
        }
    }
}

if (!$runner) {
    Fail ("No WebRTC build runner found. Looked for autoninja/ninja in PATH and: " +
          (($depotCandidates | ForEach-Object { $_ }) -join "; ") +
          ". The WebRTC checkout itself is intact; only depot_tools/Ninja discovery failed.")
}

$runnerDir = Split-Path $runner -Parent
if ($runnerDir -and $env:PATH -notlike "*$runnerDir*") {
    $env:PATH = "$runnerDir;$env:PATH"
}
Write-Host "Phase22.6q WebRTC build runner: $runnerKind -> $runner"

$content = [System.IO.File]::ReadAllText($source)
$changed = $false

if ($content -notmatch [regex]::Escape($marker)) {
    $backup = $source + ".phase22.6q.bak"
    if (!(Test-Path $backup)) {
        Copy-Item -Force $source $backup
        Write-Host "Saved WebRTC camera backend backup: $backup"
    }

    $includeAnchor = '#include <windows.media.capture.h>'
    if ($content -notlike "*$includeAnchor*") {
        Fail "Phase22.6q: WinRT include anchor not found in $source"
    }
    if ($content -notmatch '#include\s+<windows\.media\.devices\.h>') {
        $content = $content.Replace(
            $includeAnchor,
            $includeAnchor + "`r`n#include <windows.media.devices.h>")
    }

    $usingAnchor = 'using ::ABI::Windows::Media::Capture::StreamingCaptureMode;'
    if ($content -notlike "*$usingAnchor*") {
        Fail "Phase22.6q: WinRT using anchor not found in $source"
    }

    $usingLines = @(
        'using ::ABI::Windows::Media::Devices::IVideoDeviceController;',
        'using ::ABI::Windows::Media::Devices::IMediaDeviceControl;'
    )
    $missingUsing = @()
    foreach ($line in $usingLines) {
        if ($content -notlike "*$line*") {
            $missingUsing += $line
        }
    }
    if ($missingUsing.Count -gt 0) {
        $content = $content.Replace(
            $usingAnchor,
            $usingAnchor + "`r`n" + ($missingUsing -join "`r`n"))
    }

    $helper = @'

// PHASE22_6Q_W10M_STABLE_AUTOFOCUS
// 22.6p used FocusControl async operations synchronously during camera startup.
// On Lumia/W10M that destabilized MediaCapture teardown and could make the
// second physical camera fail or crash the process during a switch. Return to
// the stable Windows 10 legacy auto-focus control after the reader is running.
// This is deliberately non-blocking and never toggles focus off during teardown.
static void Phase226qEnableStableAutoFocus(IMediaCapture* media_capture) {
  if (!media_capture) {
    return;
  }

  ComPtr<IVideoDeviceController> video_controller;
  HRESULT hr = media_capture->get_VideoDeviceController(
      video_controller.ReleaseAndGetAddressOf());
  if (FAILED(hr) || !video_controller) {
    RTC_LOG(LS_WARNING) << "W10M autofocus: VideoDeviceController unavailable, hr=0x"
                        << static_cast<long>(hr);
    return;
  }

  ComPtr<IMediaDeviceControl> focus;
  hr = video_controller->get_Focus(focus.ReleaseAndGetAddressOf());
  if (FAILED(hr) || !focus) {
    RTC_LOG(LS_WARNING) << "W10M autofocus: legacy Focus control unavailable, hr=0x"
                        << static_cast<long>(hr);
    return;
  }

  boolean enabled = false;
  hr = focus->TrySetAuto(true, &enabled);
  if (FAILED(hr) || !enabled) {
    RTC_LOG(LS_WARNING) << "W10M autofocus: TrySetAuto failed, hr=0x"
                        << static_cast<long>(hr) << " enabled="
                        << static_cast<int>(enabled);
  } else {
    RTC_LOG(LS_INFO) << "W10M autofocus: stable legacy auto enabled";
  }
}
'@

    # Normalize both the previous stable helper (22.6l/n) and the risky 22.6p
    # helper to one non-blocking implementation. This lets the patch repair a
    # phone checkout that has already built/tested 22.6p without relying on a
    # particular backup file being present.
    $oldHelperPattern = '(?s)// PHASE22_6(?:L_W10M_AUTOFOCUS|P_W10M_AUTOFOCUS).*?(?=\r?\n///////////////////////////////////////////////////////////////////////////////)'
    $oldHelperRegex = New-Object System.Text.RegularExpressions.Regex($oldHelperPattern)
    if ($oldHelperRegex.IsMatch($content)) {
        $content = $oldHelperRegex.Replace($content, $helper.TrimStart([char[]]"`r`n"), 1)
    } else {
        $namespaceAnchor = "namespace webrtc {`r`nnamespace videocapturemodule {"
        if ($content -notlike "*$namespaceAnchor*") {
            $namespaceAnchor = "namespace webrtc {`nnamespace videocapturemodule {"
        }
        if ($content -notlike "*$namespaceAnchor*") {
            Fail "Phase22.6q: WinRT namespace anchor not found in $source"
        }
        $content = $content.Replace($namespaceAnchor, $namespaceAnchor + $helper)
    }

    $content = $content.Replace(
        'Phase226pEnableAutoFocus(media_capture_.Get());',
        'Phase226qEnableStableAutoFocus(media_capture_.Get());')
    $content = $content.Replace(
        'Phase226lEnableLegacyAutoFocus(media_capture_.Get());',
        'Phase226qEnableStableAutoFocus(media_capture_.Get());')

    if ($content -notlike '*Phase226qEnableStableAutoFocus(media_capture_.Get());*') {
        $capturePattern = 'if\s*\(SUCCEEDED\(hr\)\)\s*\{\s*is_capturing\s*=\s*true;\s*\}'
        $captureRegex = New-Object System.Text.RegularExpressions.Regex(
            $capturePattern,
            [System.Text.RegularExpressions.RegexOptions]::Multiline)
        if (!$captureRegex.IsMatch($content)) {
            Fail "Phase22.6q: is_capturing success anchor not found in $source"
        }
        $captureReplacement = @'
if (SUCCEEDED(hr)) {
    Phase226qEnableStableAutoFocus(media_capture_.Get());
    is_capturing = true;
  }
'@
        $content = $captureRegex.Replace($content, $captureReplacement, 1)
    }

    [System.IO.File]::WriteAllText($source, $content, (New-Object System.Text.UTF8Encoding($false)))
    $changed = $true
    Write-Host "Phase22.6q: restored stable WebRTC WinRT camera autofocus lifecycle."
}

if (!(Test-Path $library)) {
    Fail "Optimized ARM32 WebRTC library is missing: $library"
}

$sourceTime = (Get-Item $source).LastWriteTimeUtc
$libraryTime = (Get-Item $library).LastWriteTimeUtc
$needsBuild = $changed -or ($sourceTime -gt $libraryTime)

if ($needsBuild) {
    $env:DEPOT_TOOLS_WIN_TOOLCHAIN = "0"

    # Phase22.6q: Chromium's Windows tool_wrapper.py inherits Python stdout
    # encoding from the console. On a Russian cp1251 console, lib.exe/MSVC can
    # emit Unicode characters that cp1251 cannot represent, causing Python to
    # abort with UnicodeEncodeError while merely printing linker output. Force
    # child Python processes to UTF-8 and ask MSVC for English diagnostics.
    # This changes no compiler/linker inputs; it only makes the build runner
    # robust to non-ASCII diagnostics.
    $env:PYTHONIOENCODING = "utf-8"
    $env:PYTHONUTF8 = "1"
    $env:VSLANG = "1033"

    Write-Host "Phase22.6q: Python/MSVC build output forced to UTF-8/English."
    Write-Host "Incrementally rebuilding only optimized ARM32 WebRTC archive..."
    Write-Host "Runner: $runner"
    Write-Host "Out:    $outDir"
    Push-Location $WebRtcSrc
    try {
        & $runner -C $outDir "obj/webrtc.lib"
        $buildExit = $LASTEXITCODE
    } finally {
        Pop-Location
    }
    if ($buildExit -ne 0) {
        exit $buildExit
    }

    if (!(Test-Path $library)) {
        Fail "Ninja completed but WebRTC library is missing: $library"
    }
    Write-Host "WebRTC ARM32 camera backend rebuild succeeded: $library"
} else {
    Write-Host "WebRTC Phase22.6q camera backend is already patched and up to date."
}
