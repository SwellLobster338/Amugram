# Phase24.10f — Lumia 950 native camera failure investigation

## Evidence
The supplied tgcalls (2).txt corresponds to the same private call as the managed
13:41:40–13:42:24 trace. It repeatedly records:
- video_capture_winrt.cc: could not find any matching frame source;
- can't create frame source / can't start the frame reader;
- VideoCameraCapturer.cpp: failure in all HD/SD modes for two camera device IDs.

This places the observed failure before frame delivery/encoding. Network candidate
errors are also present, but the managed trace reaches Established and no local
camera frames arrive. Network errors do not explain the local zero-frame count.
The managed 0x80131509 is our InvalidOperationException timeout, not a native
camera HRESULT.

Important limitation: the backend's generic 'no matching frame source' log also
runs when an earlier MediaCapture initialization/query failed. It does not by
itself prove an unsupported format or a specific driver defect.
The current backend accepts only Color+VideoRecord sources. It filters other
types, then requests exact resolutions/frame rates. VideoPreview-only metadata
would be relevant, but has not yet been obtained from the phone.

Microsoft's camera-frame sample had a historical W10M issue reporting empty
FindAllAsync/FrameSources results. This is corroborating context, not proof of the
exact failure on this Lumia:
https://github.com/microsoft/Windows-universal-samples/issues/612
Microsoft's frame-reader documentation also demonstrates Color+VideoPreview:
https://learn.microsoft.com/en-us/windows/apps/develop/camera/process-media-frames-with-mediaframereader

## Change
After the first private camera failure, record metadata in tgcalls-managed.log:
DeviceAccessInformation.CurrentStatus, source-group count, each SourceKind and
MediaStreamType. Enumeration does not open another MediaCapture or change the
selected camera. The source query has a five-second wait bound; a later fault is
observed even after timing out. Errors from the diagnostic query are caught/logged.
Camera enumeration is no longer misleadingly labelled a successful permission check.

A failed manual camera enable now shows the existing Unigram MessagePopup with a
localized message (English and Russian resources, English fallback). The button
returns to its normal state. This build does not fix or replace native capture.

## Validation
Test-PrivateCameraStart.ps1 passes using the actual private-camera methods and
metadata method. Mocks provide Allowed access and a Color+VideoPreview source;
both appear in the log. Existing checks cover one owner under simultaneous starts,
frame confirmation, timeout cleanup, retries and rejection of stale capture.
Phone metadata, privacy state and end-to-end outgoing video remain untested.

## Device instructions (English)
Install the new diagnostic build over the current version without uninstalling.
Make one private video call and tap the camera button once. If the camera fails,
wait ten seconds, end the call, then copy both tgcalls-managed.log (account folder)
and tgcalls.txt (LocalState root) before starting another call.
Please also state whether the normal Windows Camera app works.
No Premium or purchases are needed.

## Constraints
Reuse existing ARM32 native DLLs, WebRTC, codecs and H264 PT104/105. A native backend
change is not part of this diagnostic package. Do not switch to another sensor
automatically or open a parallel capture to probe capabilities.


Final ARM Debug bundle: 26.10.6012.179. Build/packaging passed; all 151 dependency DLL hashes match .177. Evidence: _chat_archives/phase24.10f-build.log and phase24.10f-all-dll-check.txt.
Package: Amugram/AppPackages/Unigram_26.10.6012.179_Debug_Test/Unigram_26.10.6012.179_arm_Debug.appxbundle
