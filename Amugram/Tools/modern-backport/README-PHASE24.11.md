# Phase24.11 — main ARM32 build 26.10.6012.180

## Changes
- Integrates the user-confirmed Camera Lab 2 VideoPreview fallback into the main application. The original FrameReader path stays first. Fixes the custom stream sink's IMFMediaEventGenerator COM interface.
- Requests continuous autofocus at fallback startup and single/ROI focus on tap where supported. Physical focus remains unverified; fixed-focus cameras cannot refocus.
- Removes DEBUG-generated local 777000 messages headed "New language pack strings for android:". Language updates still reach the locale cache. Previously generated messages are not deleted.
- Proxy settings observe ping failures, marshal collection changes to the UI thread, serialize modifications and commit selection after a successful TDLib response. Editing retains the enabled state and reopening restores it from GetProxies.
- Protects asynchronous proxy clipboard reads and late updates.
- Adds final native diagnostics to the managed private-call log before shutdown. Does not claim to fix the one-way audio report from .169.

## Validation
ARM native and main builds passed; main build has existing warnings (69), no errors.
Actual proxy ViewModel mock tests pass: worker-thread navigation, enabled-state restore, edit preservation, failed enable, failed ping, serialized add and reopen.
Private-camera lifecycle mock tests pass. Host MF/COM sink tests pass and reproduce E_NOINTERFACE with the old interface declaration. NV12 layout checks pass. Hardware capture and focus are phone checks.
Packaged application identity is unchanged, ARM32, minimum OS 15063. Packaged calls DLL matches the integrated build.
Only Telegram.Native.Calls.dll and entrypoint/Unigram.exe differ from .179 among DLL/EXE files. Existing WebRTC archive and ContentNegotiation.cpp hashes match the pre-lab baseline; H264 104/105 negotiation is preserved.
See _chat_archives/phase24.11-package-check.json for hashes. Older .179 and pre-integration calls DLL copies remain available.

## Device checklist (no Premium or purchases)
1. Update the MAIN app to .180 without uninstalling it. Camera Lab remains separate. Open, close and reopen the app several times.
2. In a private call, enable front camera, switch to rear, disable/re-enable, then end and start another call. On rear camera point at near/far objects and tap the preview. Confirm both local preview and remote video; record whether focus changes.
3. Open proxy settings, add/enable/edit a working proxy, close and reopen the app. Confirm it remains selected and connects. Try an invalid server: settings must remain open and show an error. Test the login-screen proxy dialog on a device/account already at login; do not log out merely for this test.
4. Call Android in both directions, speak from each device, toggle mute on/off. If Android still cannot hear Mobile, end the call and send tgcalls-managed.log and tgcalls.txt, including app version and whether it was a private or group call.
5. New language updates should not generate local service-chat messages. Existing debug messages can remain.

## Limits
The one-way audio complaint was confirmed on .169 only; its cause and result on .180 are unproven. The exact login proxy crash has no supplied exception trace: changes address identifiable unhandled errors and state handling.
Legacy fallback uses NV12 640x480 at 30 fps. It activates on FrameReader start failure; a successful FrameReader producing no frames still follows the existing timeout/error path.
No paid gifts, Premium or real purchases were used for verification.
