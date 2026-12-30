param(
    [string]$WebRtcSrc = "C:\webrtc\src"
)

$ErrorActionPreference = "Stop"
$source = Join-Path $WebRtcSrc "modules\video_capture\windows\video_capture_winrt.cc"
$outDir = Join-Path $WebRtcSrc "out\msvc\uwp\Release\arm"
$library = Join-Path $outDir "obj\webrtc.lib"
$checkoutRoot = Split-Path $WebRtcSrc -Parent
$marker = "PHASE22_6T_W10M_STABLE_AUTOFOCUS"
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
Write-Host "Phase22.6t WebRTC build runner: $runnerKind -> $runner"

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

// PHASE22_6T_W10M_STABLE_AUTOFOCUS
// 22.6p used FocusControl async operations synchronously during camera startup.
// On Lumia/W10M that destabilized MediaCapture teardown and could make the
// second physical camera fail or crash the process during a switch. Return to
// the stable Windows 10 legacy auto-focus control after the reader is running.
// This is deliberately non-blocking and never toggles focus off during teardown.
static void Phase226tEnableStableAutoFocus(IMediaCapture* media_capture) {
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
    $oldHelperPattern = '(?s)// PHASE22_6(?:L_W10M_AUTOFOCUS|P_W10M_AUTOFOCUS|Q_W10M_STABLE_AUTOFOCUS|S_W10M_CONTINUOUS_AUTOFOCUS).*?(?=\r?\n///////////////////////////////////////////////////////////////////////////////)'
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
        'Phase226tEnableStableAutoFocus(media_capture_.Get());')
    $content = $content.Replace(
        'Phase226lEnableLegacyAutoFocus(media_capture_.Get());',
        'Phase226tEnableStableAutoFocus(media_capture_.Get());')
    $content = $content.Replace(
        'Phase226qEnableStableAutoFocus(media_capture_.Get());',
        'Phase226tEnableStableAutoFocus(media_capture_.Get());')
    $content = $content.Replace(
        'Phase226sEnableContinuousAutoFocus(media_capture_.Get());',
        'Phase226tEnableStableAutoFocus(media_capture_.Get());')

    if ($content -notlike '*Phase226tEnableStableAutoFocus(media_capture_.Get());*') {
        $capturePattern = 'if\s*\(SUCCEEDED\(hr\)\)\s*\{\s*is_capturing\s*=\s*true;\s*\}'
        $captureRegex = New-Object System.Text.RegularExpressions.Regex(
            $capturePattern,
            [System.Text.RegularExpressions.RegexOptions]::Multiline)
        if (!$captureRegex.IsMatch($content)) {
            Fail "Phase22.6q: is_capturing success anchor not found in $source"
        }
        $captureReplacement = @'
if (SUCCEEDED(hr)) {
    Phase226tEnableStableAutoFocus(media_capture_.Get());
    is_capturing = true;
  }
'@
        $content = $captureRegex.Replace($content, $captureReplacement, 1)
    }

    [System.IO.File]::WriteAllText($source, $content, (New-Object System.Text.UTF8Encoding($false)))
    $changed = $true
    Write-Host "Phase22.6t: removed continuous FocusControl path and restored non-blocking stable camera focus lifecycle."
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

    Write-Host "Phase22.6t: Python/MSVC build output forced to UTF-8/English."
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
    Write-Host "WebRTC Phase22.6t capture + H264 backends are already patched and up to date."
}
