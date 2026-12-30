# Lumia 950 / 15063 — confirmed empty frame-source metadata

## New device evidence
tgcalls-managed (2).log:
14:22:01 camera devices=2, front/back present;
14:22:05 camera access status=Unspecified;
14:22:05 camera source groups=0.
tgcalls (3).txt: repeated generic no-matching-source / can't-create-source /
can't-start-reader failures and exhaustion of HD/SD modes for camera IDs.

Actual .179 ARM appx manifest includes webcam and microphone DeviceCapability.
This excludes a missing webcam declaration in our shipped package.
Unspecified is not proof of granted permission. Empty metadata is established;
the underlying OS/driver/permission cause is not fully distinguished.

The native backend uses MediaCapture5.FrameSources and CreateFrameReaderAsync.
The public WinRT capture ABI supplies camera selection and counters but no raw
frame injection API. A managed-only button change cannot provide a replacement
video producer to the current WebRTC instance.

Historical corroboration (not proof of this phone's exact defect):
https://github.com/microsoft/Windows-universal-samples/issues/612

## Native scope (authorized only for a separate Camera Lab app)
Keep the current FrameReader path for working devices.
Add a legacy MediaCapture preview-to-custom-sink fallback for devices where the
frame-source path cannot initialize, with explicit logging of the true HRESULT.
Deliver uncompressed frames into the existing WebRTC capture callback.
Keep existing codec/network/signaling code, voice/group behavior, ARM32 target,
and H264 PT104/105. Avoid automatic sensor changes.
Build a separate test package; retain .179 and baseline DLL hashes for comparison.
This proposal may require relinking Telegram.Native.Calls.dll and changed capture
objects from the WebRTC library. It cannot preserve every native binary byte-for-byte.

First verify per-device privacy status and the ordinary Windows Camera app.
Do not infer successful fallback from startup or mock checks alone.
Device validation: both sensors, local/remote video, rotation, repeated toggles,
1:1 audio, group audio/video, restart and failure cleanup.

The user authorized a separate Camera Lab app on 2026-10-10. Its legacy preview
fallback is implemented and packaged under a different app/phone identity.
Main app sources, native DLL and existing WebRTC archive remain unchanged.
See ../../CameraLab/README.md and ../../CameraLab/Packages/TEST-ENGLISH.txt.
Physical Lumia validation remains pending.

