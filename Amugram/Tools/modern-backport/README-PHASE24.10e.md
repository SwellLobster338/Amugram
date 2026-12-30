# Phase24.10e — public beta investigation and camera confirmation (.177)

## Reports and evidence
The user confirmed that the additional startup, Lumia 950 camera, Russian text
and missing wallpaper blur reports refer to public beta .169.
Do not attribute those reports to .175/.176 without a new device reproduction.

The .169 startup path configured services and built the main UI before the
foreground first-frame gate introduced in .175. Earlier phone logs ended around
MainPage XAML initialization with no managed exception. Both .175 traces later
reached Main.loaded and continued until App.suspend. This supports testing the
staged startup on the affected phones; it does not prove the root cause or a fix
for every affected model. The .176 UI-thread chat snapshot fix is retained.

Recent .175 logs show about 145–160 MiB memory use against a reported 390 MiB cap.
No OOM/native fatal marker was found. Sampling cannot exclude an unrecorded
allocation spike or OS-level termination. One GB of device RAM is not itself proof.

## Changes
- TDLib logs still begin before creating the client, but default Debug verbosity
  is now 3 instead of 5, and the forced minimum is 3 instead of 4.
  Explicit user-selected higher verbosity remains supported.
- Native log rotation threshold is 16 MiB instead of 100 MiB. Rotation can retain
  a previous file, so this is not a total log-directory size cap.
  The supplied native log was approximately 95 MB; disk I/O is a plausible load
  contributor, not an established crash cause.
- Private camera start/stop/switch share an async mutex so automatic call start
  and a quick user tap cannot create overlapping camera owners.
- On W10M a camera start must deliver at least one frame within five seconds.
  Native fatal/stale capture states abort the probe; timeout detaches the
  controller, stops/releases the capture and keeps the UI off.
- The call page follows service/capture state rather than trusting a command
  return alone. Fatal loss of capture updates the button/preview on the existing
  duration timer; a pending toggle is disabled until its request finishes.
- Frame counts, dimensions and failure HRESULTs are added to tgcalls-managed.log.
  A first captured frame does not prove encoded video reached the other client.

No native binaries were rebuilt, and H264 payload types 104/105 were not changed.
There is no automatic fallback to another camera: that could unexpectedly show
a different camera to the other participant.

## Validation
Test-PrivateCameraStart.ps1 uses actual service start methods, CameraStartProbe
and DisposableMutex with mock native objects. It verifies simultaneous enables
create one owner, success requires a real mock frame, no-frame timeout detaches
and releases capture, retry succeeds and stale capture cannot report success.
It also verifies reduced logging defaults. Passed.
Device camera permissions, driver behavior and end-to-end video remain untested.

## Other findings and limits
Wallpaper blur and motion controls are explicitly hidden in BackgroundPage
for W10M performance mode. Existing comments describe prior native graphics
access violations. This is an intentional port restriction, not a missing
Telegram server feature; a safe alternative would need a separate implementation.
Several modern popup/message labels are hardcoded Russian and need localization.
They were identified but not comprehensively translated in this diagnostic build.

## Free device checklist
1. Install .177 over the beta, preserving app data. Reboot and open/close five
   times on the same devices that failed .169.
2. After login, check chat list, folders, archive and offline/reconnect behavior.
3. On Lumia 950 check Windows camera privacy permission for Unigram; close any
   other application using the camera, then start an ordinary private video call.
4. Check front camera preview, outgoing image on the other client, disable/re-enable
   video and switch front/back. Test one incoming video call too.
5. If a camera attempt fails, obtain LocalState/<account>/tgcalls-managed.log.
   Existing native call logs/debug info are also useful. The native log is needed
   to distinguish denied/busy camera, driver initialization and encoder/signaling.
6. On another startup failure send PortStartup.txt, PortStartupPrevious.txt,
   tdlib_log.txt and PortLastUnhandled.txt if present.
No gifts, purchases or Premium tests are required.

## References
TDLib log-file rotation contract:
https://core.telegram.org/tdlib/docs/classtd_1_1td__api_1_1log_stream_file.html
Microsoft camera consent/initialization requirements:
https://learn.microsoft.com/en-us/uwp/api/windows.media.capture.mediacapture
Camera enumeration alone is not proof of capture permission or successful startup.


ARM Debug build/packaging succeeded; actual manifest 26.10.6012.177. All 151 dependency DLL hashes match .176. Evidence: _chat_archives/phase24.10e-build.log and phase24.10e-all-dll-check.txt.
Package: Amugram/AppPackages/Unigram_26.10.6012.177_Debug_Test/Unigram_26.10.6012.177_arm_Debug.appxbundle
