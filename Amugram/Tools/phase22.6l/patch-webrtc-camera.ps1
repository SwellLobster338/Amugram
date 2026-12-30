param(
    [string]$WebRtcSrc = "C:\webrtc\src"
)

$ErrorActionPreference = "Stop"
$source = Join-Path $WebRtcSrc "modules\video_capture\windows\video_capture_winrt.cc"
$outDir = Join-Path $WebRtcSrc "out\msvc\uwp\Release\arm"
$library = Join-Path $outDir "obj\webrtc.lib"
$depotTools = Join-Path (Split-Path $WebRtcSrc -Parent) "depot_tools"
$ninja = Join-Path $depotTools "ninja.exe"
$marker = "PHASE22_6L_W10M_AUTOFOCUS"

function Fail([string]$Message) { throw $Message }
if (!(Test-Path $source)) { Fail "Missing WinRT camera backend: $source" }
if (!(Test-Path $outDir)) { Fail "Missing optimized ARM32 WebRTC output: $outDir" }
if (!(Test-Path $ninja)) {
    $ninjaCommand = Get-Command ninja.exe -ErrorAction SilentlyContinue
    if ($ninjaCommand) {
        $ninja = $ninjaCommand.Source
    } else {
        Fail "ninja.exe was not found in $depotTools or PATH."
    }
}

$content = [System.IO.File]::ReadAllText($source)
$changed = $false

if ($content -notmatch [regex]::Escape($marker)) {
    $backup = $source + ".phase22.6l.bak"
    if (!(Test-Path $backup)) {
        Copy-Item -Force $source $backup
        Write-Host "Saved WebRTC camera backend backup: $backup"
    }

    $includeAnchor = '#include <windows.media.capture.h>'
    if ($content -notlike "*$includeAnchor*") {
        Fail "Phase22.6l: WinRT include anchor not found in $source"
    }
    if ($content -notmatch '#include\s+<windows\.media\.devices\.h>') {
        $content = $content.Replace(
            $includeAnchor,
            $includeAnchor + "`r`n#include <windows.media.devices.h>")
    }

    $usingAnchor = 'using ::ABI::Windows::Media::Capture::StreamingCaptureMode;'
    if ($content -notlike "*$usingAnchor*") {
        Fail "Phase22.6l: WinRT using anchor not found in $source"
    }
    if ($content -notmatch 'using ::ABI::Windows::Media::Devices::IVideoDeviceController;') {
        $content = $content.Replace(
            $usingAnchor,
            $usingAnchor + "`r`n" +
            'using ::ABI::Windows::Media::Devices::IVideoDeviceController;' + "`r`n" +
            'using ::ABI::Windows::Media::Devices::IMediaDeviceControl;')
    }

    $namespaceAnchor = "namespace webrtc {`r`nnamespace videocapturemodule {"
    if ($content -notlike "*$namespaceAnchor*") {
        # Some checkouts use LF only. Normalize the anchor without rewriting the file.
        $namespaceAnchor = "namespace webrtc {`nnamespace videocapturemodule {"
    }
    if ($content -notlike "*$namespaceAnchor*") {
        Fail "Phase22.6l: WinRT namespace anchor not found in $source"
    }

    $helper = @'

// PHASE22_6L_W10M_AUTOFOCUS
// The old WinRTC reader never touches VideoDeviceController, so Lumia keeps the
// driver's initial focus state. Use the Windows 10 legacy Focus control after
// the MediaFrameReader is actually running. TrySetAuto is available from 10240
// and maps cleanly to Lumia camera drivers without pulling newer WinRT APIs.
static void Phase226lEnableLegacyAutoFocus(IMediaCapture* media_capture) {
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
                        << static_cast<long>(hr) << " enabled=" << static_cast<int>(enabled);
  } else {
    RTC_LOG(LS_INFO) << "W10M autofocus enabled";
  }
}
'@

    $content = $content.Replace($namespaceAnchor, $namespaceAnchor + $helper)

    $capturePattern = 'if\s*\(SUCCEEDED\(hr\)\)\s*\{\s*is_capturing\s*=\s*true;\s*\}'
    $captureRegex = New-Object System.Text.RegularExpressions.Regex(
        $capturePattern,
        [System.Text.RegularExpressions.RegexOptions]::Multiline)
    if (!$captureRegex.IsMatch($content)) {
        Fail "Phase22.6l: is_capturing success anchor not found in $source"
    }
    $captureReplacement = @'
if (SUCCEEDED(hr)) {
    Phase226lEnableLegacyAutoFocus(media_capture_.Get());
    is_capturing = true;
  }
'@
    $content = $captureRegex.Replace($content, $captureReplacement, 1)

    [System.IO.File]::WriteAllText($source, $content, (New-Object System.Text.UTF8Encoding($false)))
    $changed = $true
    Write-Host "Patched WebRTC WinRT camera backend: device autofocus enabled."
}

if (!(Test-Path $library)) {
    Fail "Optimized ARM32 WebRTC library is missing: $library"
}

$sourceTime = (Get-Item $source).LastWriteTimeUtc
$libraryTime = (Get-Item $library).LastWriteTimeUtc
$needsBuild = $changed -or ($sourceTime -gt $libraryTime)

if ($needsBuild) {
    $env:DEPOT_TOOLS_WIN_TOOLCHAIN = "0"
    if ($env:PATH -notlike "*$depotTools*") {
        $env:PATH = "$depotTools;$env:PATH"
    }

    Write-Host "Incrementally rebuilding only optimized ARM32 WebRTC archive..."
    Write-Host "Ninja: $ninja"
    Write-Host "Out:   $outDir"
    & $ninja -C $outDir "obj/webrtc.lib"
    if ($LASTEXITCODE -ne 0) {
        exit $LASTEXITCODE
    }

    if (!(Test-Path $library)) {
        Fail "Ninja completed but WebRTC library is missing: $library"
    }
    Write-Host "WebRTC ARM32 camera backend rebuild succeeded: $library"
} else {
    Write-Host "WebRTC Phase22.6l camera backend is already patched and up to date."
}
