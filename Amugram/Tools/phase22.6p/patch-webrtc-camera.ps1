param(
    [string]$WebRtcSrc = "C:\webrtc\src"
)

$ErrorActionPreference = "Stop"
$source = Join-Path $WebRtcSrc "modules\video_capture\windows\video_capture_winrt.cc"
$outDir = Join-Path $WebRtcSrc "out\msvc\uwp\Release\arm"
$library = Join-Path $outDir "obj\webrtc.lib"
$checkoutRoot = Split-Path $WebRtcSrc -Parent
$marker = "PHASE22_6P_W10M_AUTOFOCUS"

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
Write-Host "Phase22.6p WebRTC build runner: $runnerKind -> $runner"

$content = [System.IO.File]::ReadAllText($source)
$changed = $false

if ($content -notmatch [regex]::Escape($marker)) {
    $backup = $source + ".phase22.6p.bak"
    if (!(Test-Path $backup)) {
        Copy-Item -Force $source $backup
        Write-Host "Saved WebRTC camera backend backup: $backup"
    }

    $includeAnchor = '#include <windows.media.capture.h>'
    if ($content -notlike "*$includeAnchor*") {
        Fail "Phase22.6p: WinRT include anchor not found in $source"
    }
    if ($content -notmatch '#include\s+<windows\.media\.devices\.h>') {
        $content = $content.Replace(
            $includeAnchor,
            $includeAnchor + "`r`n#include <windows.media.devices.h>")
    }

    $usingAnchor = 'using ::ABI::Windows::Media::Capture::StreamingCaptureMode;'
    if ($content -notlike "*$usingAnchor*") {
        Fail "Phase22.6p: WinRT using anchor not found in $source"
    }

    $usingLines = @(
        'using ::ABI::Windows::Media::Devices::IVideoDeviceController;',
        'using ::ABI::Windows::Media::Devices::IMediaDeviceControl;',
        'using ::ABI::Windows::Media::Devices::IAdvancedVideoCaptureDeviceController2;',
        'using ::ABI::Windows::Media::Devices::IFocusControl;'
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

// PHASE22_6P_W10M_AUTOFOCUS
// Lumia's legacy MediaDeviceControl::TrySetAuto alone can report success without
// actually kicking the lens. Prefer the Windows 10 FocusControl exposed by
// IAdvancedVideoCaptureDeviceController2 after MediaFrameReader has started,
// select the Auto preset, wait for it to apply, and request an initial focus.
// Keep the old MediaDeviceControl path as a fallback for older Lumia drivers.
static void Phase226pEnableAutoFocus(IMediaCapture* media_capture) {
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

  bool advanced_focus_enabled = false;
  ComPtr<IAdvancedVideoCaptureDeviceController2> advanced_controller;
  HRESULT advanced_hr = video_controller.As(&advanced_controller);
  if (SUCCEEDED(advanced_hr) && advanced_controller) {
    ComPtr<IFocusControl> focus_control;
    advanced_hr = advanced_controller->get_FocusControl(
        focus_control.ReleaseAndGetAddressOf());

    boolean supported = false;
    if (SUCCEEDED(advanced_hr) && focus_control &&
        SUCCEEDED(focus_control->get_Supported(&supported)) && supported) {
      ComPtr<IAsyncAction> preset_action;
      HRESULT preset_hr = focus_control->SetPresetWithCompletionOptionAsync(
          ABI::Windows::Media::Devices::FocusPreset_Auto,
          true,
          preset_action.ReleaseAndGetAddressOf());
      if (SUCCEEDED(preset_hr) && preset_action) {
        preset_hr = WaitForAsyncAction(preset_action.Get(), 1500);
      }

      ComPtr<IAsyncAction> focus_action;
      HRESULT focus_hr = focus_control->FocusAsync(
          focus_action.ReleaseAndGetAddressOf());
      if (SUCCEEDED(focus_hr) && focus_action) {
        focus_hr = WaitForAsyncAction(focus_action.Get(), 1500);
      }

      if (SUCCEEDED(preset_hr) || SUCCEEDED(focus_hr)) {
        advanced_focus_enabled = true;
        RTC_LOG(LS_INFO) << "W10M autofocus: FocusControl Auto preset applied; preset_hr=0x"
                         << static_cast<long>(preset_hr) << " focus_hr=0x"
                         << static_cast<long>(focus_hr);
      } else {
        RTC_LOG(LS_WARNING) << "W10M autofocus: FocusControl failed; preset_hr=0x"
                            << static_cast<long>(preset_hr) << " focus_hr=0x"
                            << static_cast<long>(focus_hr);
      }
    } else {
      RTC_LOG(LS_WARNING) << "W10M autofocus: FocusControl unsupported/unavailable, hr=0x"
                          << static_cast<long>(advanced_hr)
                          << " supported=" << static_cast<int>(supported);
    }
  }

  // Lumia firmware often implements the legacy focus toggle even when the
  // richer FocusControl is partial. Toggle it off/on to force the driver to
  // restart continuous autofocus instead of leaving the initial lens position.
  ComPtr<IMediaDeviceControl> legacy_focus;
  HRESULT legacy_hr = video_controller->get_Focus(
      legacy_focus.ReleaseAndGetAddressOf());
  if (SUCCEEDED(legacy_hr) && legacy_focus) {
    boolean ignored = false;
    legacy_focus->TrySetAuto(false, &ignored);

    boolean enabled = false;
    legacy_hr = legacy_focus->TrySetAuto(true, &enabled);
    if (SUCCEEDED(legacy_hr) && enabled) {
      RTC_LOG(LS_INFO) << "W10M autofocus: legacy continuous-auto toggle enabled"
                       << (advanced_focus_enabled ? " after FocusControl" : "");
      return;
    }
  }

  if (!advanced_focus_enabled) {
    RTC_LOG(LS_WARNING) << "W10M autofocus: no supported autofocus path, legacy_hr=0x"
                        << static_cast<long>(legacy_hr);
  }
}
'@

    # Replace the exact helper previously injected by Phase22.6l/n. It lives
    # directly before the first separator comment in this backend.
    $oldHelperPattern = '(?s)// PHASE22_6L_W10M_AUTOFOCUS.*?(?=\r?\n///////////////////////////////////////////////////////////////////////////////)'
    $oldHelperRegex = New-Object System.Text.RegularExpressions.Regex($oldHelperPattern)
    if ($oldHelperRegex.IsMatch($content)) {
        $content = $oldHelperRegex.Replace($content, $helper.TrimStart([char[]]"`r`n"), 1)
    } else {
        $namespaceAnchor = "namespace webrtc {`r`nnamespace videocapturemodule {"
        if ($content -notlike "*$namespaceAnchor*") {
            $namespaceAnchor = "namespace webrtc {`nnamespace videocapturemodule {"
        }
        if ($content -notlike "*$namespaceAnchor*") {
            Fail "Phase22.6p: WinRT namespace anchor not found in $source"
        }
        $content = $content.Replace($namespaceAnchor, $namespaceAnchor + $helper)
    }

    if ($content -like '*Phase226lEnableLegacyAutoFocus(media_capture_.Get());*') {
        $content = $content.Replace(
            'Phase226lEnableLegacyAutoFocus(media_capture_.Get());',
            'Phase226pEnableAutoFocus(media_capture_.Get());')
    } elseif ($content -notlike '*Phase226pEnableAutoFocus(media_capture_.Get());*') {
        $capturePattern = 'if\s*\(SUCCEEDED\(hr\)\)\s*\{\s*is_capturing\s*=\s*true;\s*\}'
        $captureRegex = New-Object System.Text.RegularExpressions.Regex(
            $capturePattern,
            [System.Text.RegularExpressions.RegexOptions]::Multiline)
        if (!$captureRegex.IsMatch($content)) {
            Fail "Phase22.6p: is_capturing success anchor not found in $source"
        }
        $captureReplacement = @'
if (SUCCEEDED(hr)) {
    Phase226pEnableAutoFocus(media_capture_.Get());
    is_capturing = true;
  }
'@
        $content = $captureRegex.Replace($content, $captureReplacement, 1)
    }

    [System.IO.File]::WriteAllText($source, $content, (New-Object System.Text.UTF8Encoding($false)))
    $changed = $true
    Write-Host "Phase22.6p: patched WebRTC WinRT camera backend with FocusControl autofocus."
}

if (!(Test-Path $library)) {
    Fail "Optimized ARM32 WebRTC library is missing: $library"
}

$sourceTime = (Get-Item $source).LastWriteTimeUtc
$libraryTime = (Get-Item $library).LastWriteTimeUtc
$needsBuild = $changed -or ($sourceTime -gt $libraryTime)

if ($needsBuild) {
    $env:DEPOT_TOOLS_WIN_TOOLCHAIN = "0"

    # Phase22.6p: Chromium's Windows tool_wrapper.py inherits Python stdout
    # encoding from the console. On a Russian cp1251 console, lib.exe/MSVC can
    # emit Unicode characters that cp1251 cannot represent, causing Python to
    # abort with UnicodeEncodeError while merely printing linker output. Force
    # child Python processes to UTF-8 and ask MSVC for English diagnostics.
    # This changes no compiler/linker inputs; it only makes the build runner
    # robust to non-ASCII diagnostics.
    $env:PYTHONIOENCODING = "utf-8"
    $env:PYTHONUTF8 = "1"
    $env:VSLANG = "1033"

    Write-Host "Phase22.6p: Python/MSVC build output forced to UTF-8/English."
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
    Write-Host "WebRTC Phase22.6p camera backend is already patched and up to date."
}
