param(
    [string]$WebRtcSrc = "C:\webrtc\src"
)

$ErrorActionPreference = "Stop"
$source = Join-Path $WebRtcSrc "modules\video_capture\windows\video_capture_winrt.cc"
$outDir = Join-Path $WebRtcSrc "out\msvc\uwp\Release\arm"
$library = Join-Path $outDir "obj\webrtc.lib"
$checkoutRoot = Split-Path $WebRtcSrc -Parent
$marker = "PHASE22_6S_W10M_CONTINUOUS_AUTOFOCUS"
$frameLatchMarker = "PHASE22_6R_FRAME_ARRIVED_LATCH"
$rateFixMarker = "PHASE22_6R_H264_RATE_RECONFIG"
$encoderSource = Join-Path $WebRtcSrc "modules\video_coding\codecs\h264\win\encoder\h264_encoder_mf_impl.cc"

function Fail([string]$Message) { throw $Message }
if (!(Test-Path $source)) { Fail "Missing WinRT camera backend: $source" }
if (!(Test-Path $encoderSource)) { Fail "Missing MF H264 encoder backend: $encoderSource" }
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
Write-Host "Phase22.6s WebRTC build runner: $runnerKind -> $runner"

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
    if ($content -notmatch '#include\s+<wrl/wrappers/corewrappers\.h>') {
        $content = $content.Replace(
            '#include <windows.media.devices.h>',
            '#include <windows.media.devices.h>' + "`r`n#include <wrl/wrappers/corewrappers.h>")
    }

    $usingAnchor = 'using ::ABI::Windows::Media::Capture::StreamingCaptureMode;'
    if ($content -notlike "*$usingAnchor*") {
        Fail "Phase22.6q: WinRT using anchor not found in $source"
    }

    $usingLines = @(
        'using ::ABI::Windows::Media::Devices::IVideoDeviceController;',
        'using ::ABI::Windows::Media::Devices::IMediaDeviceControl;',
        'using ::ABI::Windows::Media::Devices::IAdvancedVideoCaptureDeviceController2;',
        'using ::ABI::Windows::Media::Devices::IFocusControl;',
        'using ::ABI::Windows::Media::Devices::IFocusControl2;',
        'using ::ABI::Windows::Media::Devices::IFocusSettings;'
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

// PHASE22_6S_W10M_CONTINUOUS_AUTOFOCUS
// Configure real Windows 10 continuous autofocus only after MediaFrameReader
// is running. Unlike 22.6p, do not synchronously wait on Unlock/Focus async
// operations and never toggle focus off during teardown. That preserves the
// stable 22.6r camera-switch lifecycle while actually selecting Continuous AF.
static void Phase226sEnableContinuousAutoFocus(IMediaCapture* media_capture) {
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

  bool continuous_started = false;
  ComPtr<IAdvancedVideoCaptureDeviceController2> advanced_controller;
  HRESULT advanced_hr = video_controller.As(&advanced_controller);
  if (SUCCEEDED(advanced_hr) && advanced_controller) {
    ComPtr<IFocusControl> focus_control;
    advanced_hr = advanced_controller->get_FocusControl(
        focus_control.ReleaseAndGetAddressOf());

    boolean supported = false;
    if (SUCCEEDED(advanced_hr) && focus_control &&
        SUCCEEDED(focus_control->get_Supported(&supported)) && supported) {
      ComPtr<IFocusControl2> focus_control2;
      HRESULT focus2_hr = focus_control.As(&focus_control2);
      if (SUCCEEDED(focus2_hr) && focus_control2) {
        ComPtr<IInspectable> settings_object;
        HRESULT settings_hr = RoActivateInstance(
            Microsoft::WRL::Wrappers::HStringReference(
                L"Windows.Media.Devices.FocusSettings").Get(),
            settings_object.ReleaseAndGetAddressOf());
        ComPtr<IFocusSettings> settings;
        if (SUCCEEDED(settings_hr) && settings_object) {
          settings_hr = settings_object.As(&settings);
        }

        if (SUCCEEDED(settings_hr) && settings) {
          settings_hr = settings->put_Mode(
              ABI::Windows::Media::Devices::FocusMode_Continuous);
          if (SUCCEEDED(settings_hr)) {
            settings_hr = settings->put_AutoFocusRange(
                ABI::Windows::Media::Devices::AutoFocusRange_FullRange);
          }
          if (SUCCEEDED(settings_hr)) {
            // Continuous mode must not block capture/switch while searching.
            settings_hr = settings->put_WaitForFocus(false);
          }
          if (SUCCEEDED(settings_hr)) {
            settings_hr = focus_control2->Configure(settings.Get());
          }

          if (SUCCEEDED(settings_hr)) {
            ComPtr<ABI::Windows::Foundation::IAsyncAction> focus_action;
            const HRESULT focus_hr = focus_control->FocusAsync(
                focus_action.ReleaseAndGetAddressOf());
            if (SUCCEEDED(focus_hr)) {
              continuous_started = true;
              RTC_LOG(LS_INFO) << "W10M autofocus: Continuous/FullRange started";
            } else {
              RTC_LOG(LS_WARNING) << "W10M autofocus: FocusAsync start failed, hr=0x"
                                  << static_cast<long>(focus_hr);
            }
          } else {
            RTC_LOG(LS_WARNING) << "W10M autofocus: Continuous Configure failed, hr=0x"
                                << static_cast<long>(settings_hr);
          }
        } else {
          RTC_LOG(LS_WARNING) << "W10M autofocus: FocusSettings activation failed, hr=0x"
                              << static_cast<long>(settings_hr);
        }
      }
    }
  }

  if (continuous_started) {
    return;
  }

  // Fallback for Lumia drivers that expose only the old MediaDeviceControl.
  ComPtr<IMediaDeviceControl> legacy_focus;
  HRESULT legacy_hr = video_controller->get_Focus(
      legacy_focus.ReleaseAndGetAddressOf());
  if (SUCCEEDED(legacy_hr) && legacy_focus) {
    boolean enabled = false;
    legacy_hr = legacy_focus->TrySetAuto(true, &enabled);
    if (SUCCEEDED(legacy_hr) && enabled) {
      RTC_LOG(LS_INFO) << "W10M autofocus: legacy auto fallback enabled";
      return;
    }
  }

  RTC_LOG(LS_WARNING) << "W10M autofocus: no supported autofocus mode, hr=0x"
                      << static_cast<long>(legacy_hr);
}
'@

    # Normalize both the previous stable helper (22.6l/n) and the risky 22.6p
    # helper to one non-blocking implementation. This lets the patch repair a
    # phone checkout that has already built/tested 22.6p without relying on a
    # particular backup file being present.
    $oldHelperPattern = '(?s)// PHASE22_6(?:L_W10M_AUTOFOCUS|P_W10M_AUTOFOCUS|Q_W10M_STABLE_AUTOFOCUS).*?(?=\r?\n///////////////////////////////////////////////////////////////////////////////)'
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
        'Phase226sEnableContinuousAutoFocus(media_capture_.Get());')
    $content = $content.Replace(
        'Phase226lEnableLegacyAutoFocus(media_capture_.Get());',
        'Phase226sEnableContinuousAutoFocus(media_capture_.Get());')
    $content = $content.Replace(
        'Phase226qEnableStableAutoFocus(media_capture_.Get());',
        'Phase226sEnableContinuousAutoFocus(media_capture_.Get());')

    if ($content -notlike '*Phase226sEnableContinuousAutoFocus(media_capture_.Get());*') {
        $capturePattern = 'if\s*\(SUCCEEDED\(hr\)\)\s*\{\s*is_capturing\s*=\s*true;\s*\}'
        $captureRegex = New-Object System.Text.RegularExpressions.Regex(
            $capturePattern,
            [System.Text.RegularExpressions.RegexOptions]::Multiline)
        if (!$captureRegex.IsMatch($content)) {
            Fail "Phase22.6q: is_capturing success anchor not found in $source"
        }
        $captureReplacement = @'
if (SUCCEEDED(hr)) {
    Phase226sEnableContinuousAutoFocus(media_capture_.Get());
    is_capturing = true;
  }
'@
        $content = $captureRegex.Replace($content, $captureReplacement, 1)
    }

    [System.IO.File]::WriteAllText($source, $content, (New-Object System.Text.UTF8Encoding($false)))
    $changed = $true
    Write-Host "Phase22.6s: configured non-blocking continuous autofocus on the live WinRT camera."
}


# Phase22.6r: fix the WinRTC capture teardown race that is especially easy to
# hit when switching front/back repeatedly. This is the upstream UnigramDev
# fix 4ea3b7ba: FrameArrived no longer captures the capture object raw; the
# delegate and owner share a latch, and destruction clears it under a mutex so
# an in-flight callback is joined before VideoCaptureImpl/api_lock_ can die.
$content = [System.IO.File]::ReadAllText($source)
if ($content -notmatch [regex]::Escape($frameLatchMarker)) {
    $backup = $source + ".phase22.6r.bak"
    if (!(Test-Path $backup)) {
        Copy-Item -Force $source $backup
        Write-Host "Saved WebRTC capture teardown backup: $backup"
    }

    if ($content -notmatch '#include\s+<memory>') {
        $content = $content.Replace('#include <functional>', "#include <functional>`r`n#include <memory>")
    }
    if ($content -notmatch '#include\s+"rtc_base/synchronization/mutex.h"') {
        $content = $content.Replace('#include "rtc_base/logging.h"', ('#include "rtc_base/logging.h"' + "`r`n" + '#include "rtc_base/synchronization/mutex.h"'))
    }

    $structAnchor = 'struct VideoCaptureWinRTInternal {'
    if ($content -notlike "*$structAnchor*") {
        Fail "Phase22.6r: VideoCaptureWinRTInternal anchor not found in $source"
    }
    $latchBlock = @'
// PHASE22_6R_FRAME_ARRIVED_LATCH
struct VideoCaptureWinRTInternal;

// remove_FrameArrived does not join a handler already dispatched to a media
// foundation work queue thread. Co-own this latch with the delegate: clearing
// owner under the mutex waits out a delivery in flight and turns later ones
// into no-ops before the capture module/api_lock_ is destroyed.
struct FrameArrivedLatch {
  Mutex lock;
  VideoCaptureWinRTInternal* owner = nullptr;
};

'@
    $content = $content.Replace($structAnchor, $latchBlock + $structAnchor)

    $memberAnchor = @'
  bool is_capturing = false;
  PFNIncomingFrameType pfn_incoming_frame_;
};
'@
    if (!$content.Contains($memberAnchor)) {
        Fail "Phase22.6r: FrameArrived latch member anchor not found in $source"
    }
    $memberReplacement = @'
  bool is_capturing = false;
  PFNIncomingFrameType pfn_incoming_frame_;

  const std::shared_ptr<FrameArrivedLatch> frame_arrived_latch_ =
      std::make_shared<FrameArrivedLatch>();
};
'@
    $content = $content.Replace($memberAnchor, $memberReplacement)

    $ctorOld = @'
VideoCaptureWinRTInternal::VideoCaptureWinRTInternal(
    const PFNIncomingFrameType& pfn_incoming_frame)
    : pfn_incoming_frame_(pfn_incoming_frame) {}
'@
    $ctorNew = @'
VideoCaptureWinRTInternal::VideoCaptureWinRTInternal(
    const PFNIncomingFrameType& pfn_incoming_frame)
    : pfn_incoming_frame_(pfn_incoming_frame) {
  frame_arrived_latch_->owner = this;
}
'@
    if ($content.Contains($ctorOld)) {
        $content = $content.Replace($ctorOld, $ctorNew)
    } elseif ($content -notlike '*frame_arrived_latch_->owner = this;*') {
        Fail "Phase22.6r: constructor anchor not found in $source"
    }

    $dtorAnchor = @'
VideoCaptureWinRTInternal::~VideoCaptureWinRTInternal() {
  HRESULT hr = S_OK;
'@
    $dtorReplacement = @'
VideoCaptureWinRTInternal::~VideoCaptureWinRTInternal() {
  // Has to come first: everything below assumes no frame is being delivered.
  {
    MutexLock lock(&frame_arrived_latch_->lock);
    frame_arrived_latch_->owner = nullptr;
  }

  HRESULT hr = S_OK;
'@
    if ($content.Contains($dtorAnchor)) {
        $content = $content.Replace($dtorAnchor, $dtorReplacement)
    } elseif ($content -notlike '*frame_arrived_latch_->owner = nullptr;*') {
        Fail "Phase22.6r: destructor anchor not found in $source"
    }

    $callbackOld = @'
            [this](IMediaFrameReader* pSender,
                   IMediaFrameArrivedEventArgs* pEventArgs) {
              return this->FrameArrived(pSender, pEventArgs);
            })
'@
    $callbackNew = @'
            [latch = frame_arrived_latch_](
                IMediaFrameReader* pSender,
                IMediaFrameArrivedEventArgs* pEventArgs) {
              MutexLock lock(&latch->lock);
              return latch->owner
                         ? latch->owner->FrameArrived(pSender, pEventArgs)
                         : S_OK;
            })
'@
    if ($content.Contains($callbackOld)) {
        $content = $content.Replace($callbackOld, $callbackNew)
    } elseif ($content -notmatch [regex]::Escape('[latch = frame_arrived_latch_]')) {
        Fail "Phase22.6r: FrameArrived callback anchor not found in $source"
    }

    [System.IO.File]::WriteAllText($source, $content, (New-Object System.Text.UTF8Encoding($false)))
    $changed = $true
    Write-Host "Phase22.6r: applied WinRTC FrameArrived teardown latch (4ea3b7ba)."
}

# Phase22.6r: the current ARM32 checkout is 801b0136. Its MF H264 encoder still
# reconfigures a resolution change with next_target_bps_/next_frame_rate_. Those
# variables are only valid for a postponed SetRates and can otherwise be zero or
# stale, producing an encoder media type with 0 bitrate/0 fps. Apply the upstream
# e5c55527 rate-plumbing fix so quality-scaler/resolution changes retain the
# current bitrate and framerate rather than collapsing picture quality/latency.
$encoderContent = [System.IO.File]::ReadAllText($encoderSource)
if ($encoderContent -notmatch [regex]::Escape($rateFixMarker)) {
    $encoderBackup = $encoderSource + ".phase22.6r.bak"
    if (!(Test-Path $encoderBackup)) {
        Copy-Item -Force $encoderSource $encoderBackup
        Write-Host "Saved H264 MF encoder backup: $encoderBackup"
    }

    $rateOld = @'
    if (res_changed || should_change_rate_now) {
      int res = ReconfigureSinkWriter(cur_width, cur_height, next_target_bps_,
                                      next_frame_rate_);
'@
    $rateNew = @'
    if (res_changed || should_change_rate_now) {
      // PHASE22_6R_H264_RATE_RECONFIG
      // next_* only holds a rate a postponed SetRates asked for. A resolution
      // change on its own must keep the writer's current rate/fps.
      UINT32 target_bps = should_change_rate_now ? next_target_bps_ : target_bps_;
      UINT32 frame_rate = should_change_rate_now ? next_frame_rate_ : frame_rate_;

      int res =
          ReconfigureSinkWriter(cur_width, cur_height, target_bps, frame_rate);
'@
    if ($encoderContent.Contains($rateOld)) {
        $encoderContent = $encoderContent.Replace($rateOld, $rateNew)
    } elseif ($encoderContent -notlike '*should_change_rate_now ? next_target_bps_ : target_bps_*') {
        Fail "Phase22.6r: H264 rate-reconfigure anchor not found in $encoderSource"
    }

    [System.IO.File]::WriteAllText($encoderSource, $encoderContent, (New-Object System.Text.UTF8Encoding($false)))
    $changed = $true
    Write-Host "Phase22.6r: applied MF H264 current-rate-on-resolution-change fix (e5c55527)."
}

if (!(Test-Path $library)) {
    Fail "Optimized ARM32 WebRTC library is missing: $library"
}

$sourceTime = (Get-Item $source).LastWriteTimeUtc
$encoderSourceTime = (Get-Item $encoderSource).LastWriteTimeUtc
$libraryTime = (Get-Item $library).LastWriteTimeUtc
$needsBuild = $changed -or ($sourceTime -gt $libraryTime) -or ($encoderSourceTime -gt $libraryTime)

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

    Write-Host "Phase22.6s: Python/MSVC build output forced to UTF-8/English."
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
    Write-Host "WebRTC ARM32 capture + H264 backend rebuild succeeded: $library"
} else {
    Write-Host "WebRTC Phase22.6s camera/autofocus + H264 backends are already patched and up to date."
}
