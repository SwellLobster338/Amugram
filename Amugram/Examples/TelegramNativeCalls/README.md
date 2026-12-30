# Telegram.Native.Calls — ARM32 usage example

C# / UWP, Windows 10 Mobile 15063 or later. This example targets the exact ARM32 WinMD shipped in Amugram .226. It is an integration sample, not a standalone Telegram client: your application must own TDLib authorization, call IDs, permissions, signaling and UI.

## Files

- `CallsExample.cs`: private calls, all private-call events/audio controls, camera controls and diagnostics, local/remote Composition output, group calls, participant video/volume and device enumeration.
- `ARM32-API.md` and `idl/`: complete public ARM32 signatures, including properties, enums and event payloads. Desktop-only APIs are deliberately excluded.
- `native/`: matching ARM32 binaries and WinMD copied from the signed .226 package. `SHA256SUMS.txt` identifies every included binary.
- `CallProtocolFactory.cs`: actual Amugram TDLib/native protocol and server conversion code, with its namespace changed for this example.
- `VerifyExample.ps1`: repeatable C# type check using the installed UWP/TDLib reference assemblies. Override its path parameters on another machine. It does not deploy an application or execute a call.

Add the C# sources to a C# UWP project, set platform **ARM**, and reference `native/Telegram.Native.Calls.winmd`. Add your matching TDLib SDK reference for `CallProtocolFactory.cs` (the other sample source has no TDLib dependency). Package `native/*.dll` with the application and ensure the WinRT component's activatable classes are registered by the UWP packaging targets. Preserve the matching Microsoft.VCLibs ARM Debug framework dependency in `Dependencies/ARM`: this is a Debug native build. Do not mix x86/ARM64 DLLs or an unrelated WinMD. Required manifest capabilities for audio/video: `microphone`, `webcam`, `internetClient`, and `privateNetworkClientServer` for local-network connectivity. Obtain the user's microphone/camera permission before starting capture; avoid opening a throwaway MediaCapture immediately before native startup on W10M.

## Private call: TDLib integration

1. `CallProtocolFactory.CreateModern()` maps `VoipManager.Protocol` (UDP flags, min/max layer, library versions) to TDLib's `CallProtocol`. Use it in `CreateCall` / `AcceptCall`.
2. Create a `PrivateCall` object as soon as this call ID is known, so early signaling can be queued. The host must filter all updates by call ID.
3. Wait for `CallStateReady`, then build the descriptor from its authentic data. Choose the negotiated common library version; do not hard-code one or invent keys/server credentials.

```csharp
var call = new PrivateCall(
    bytes => protoService.Send(new Telegram.Td.Api.SendCallSignalingData(callId, bytes)),
    text => System.Diagnostics.Debug.WriteLine(text));

// In UpdateCallSignalingData for callId:
call.ReceiveSignaling(update.Data);

// After UpdateCall.State becomes CallStateReady:
var descriptor = new Telegram.Native.Calls.VoipDescriptor
{
    Version = negotiatedLibraryVersion,
    CustomParameters = ready.CustomParameters ?? "",
    InitializationTimeout = 10.0, // seconds; use the host's configured timeout
    ReceiveTimeout = 20.0,
    PersistentState = new byte[0], // optional native persistent state input
    Servers = CallProtocolFactory.CreateServers(ready.Servers),
    EncryptionKey = ready.EncryptionKey, // exactly 256 bytes, supplied by TDLib
    IsOutgoing = tdCall.IsOutgoing,
    EnableP2p = ready.Protocol.UdpP2p && ready.AllowP2p,
    AudioInputId = "",  // empty selects the default device
    AudioOutputId = ""
};
call.Start(descriptor, remoteView.Sink);
call.ConfigureAudio(false, "", "", true, 0, false, false);
```

The snippet's `protoService`, `callId`, `ready`, `tdCall`, `negotiatedLibraryVersion`, `remoteView` and `update` are host-owned values. They are not global variables supplied by the example. TDLib versions may use different request names/signatures; use the types in your matched TDLib SDK.

Native `Stop()` only stops the media engine. The host must send `DiscardCall`, supplying actual duration/video state and preferred relay where applicable, and stop on TDLib discarded/error states. Do not log encryption keys, credentials or raw signaling. `GetDebugInfo()` is diagnostic engine output; redact it before publishing.

## Video and local preview

Create two XAML `Grid` containers: one for the remote video, one with a nonzero size (e.g. 110×148) for the local preview. On the UI thread, after layout:

```csharp
var remoteView = new VideoView(RemoteGrid, mirror: false, crop: false);
var localView = new VideoView(LocalGrid, mirror: true, crop: true);
var cameras = await Devices.Cameras();
// Choose DeviceInformation.Id by actual enclosure/location, with a rear-camera
// fallback on devices without a front camera; never assume cameras[0] is front.
call.EnableCamera(selectedDevice.Id, localView.Sink);
call.Focus(0.5f, 0.5f); // Returns false when focus cannot be applied.
call.RotateCamera(90);
call.PauseCamera(true);
call.PauseCamera(false);
call.SwitchCamera(otherDevice.Id, frontCamera: false, preview: localView.Sink);
var cameraDiagnostics = call.CameraInfo();
```

The sender camera and preview use the SAME capture. Do not open another MediaCapture for preview. Attach the preview output after `SetVideoCapture`. Update rotation/mirroring for the selected camera and device orientation. Marshal native callbacks to the UI dispatcher when touching XAML; audio/frame events should not trigger a UI dispatch on every sample/frame. Serialize camera enable/disable/switch/stop operations in the host. The sample uses a single owner for each capture; do not share one capture between two active call managers.

Shutdown order: stop/detach captures and manager, then dispose local/remote `VideoView` objects on the UI thread. When host navigation can tear down views before a call ends, call `AttachRemoteVideo(null)` and detach the local capture output first. Do not destroy an output while it is still attached to a manager/capture.

## Group calls

```csharp
var group = new GroupCall("", "", conference: false, log: System.Diagnostics.Debug.WriteLine);
group.CreateJoinPayload((ssrc, json) => {
    // Host: TDLib JoinVideoChat with GroupCallJoinParameters(ssrc,json,muted,...).
    // On success, reject a stream=true response in this ARM build, then:
    // group.ApplyJoinResponse(response.TextValue);
});
group.ConfigureAudio(muted: false, noiseSuppression: true, inputId: "", outputId: "");
group.SetParticipantVolume(participantAudioSsrc, 1.0);
```

Synchronize mute/video state with TDLib as well as the native engine, respecting server-enforced mute/admin rules. Populate source groups and endpoints from TDLib participant metadata, not arbitrary values. `MakeSourceGroup` / `MakeChannel` build incoming video channel descriptions; `RequestVideo` subscribes and `AttachParticipantVideo` binds the participant's endpoint to a sink. `AttachCamera` attaches a host-owned camera; set its output/state separately using the same sequence as the private call. `RemoveParticipants` removes actual departing SSRCs. Stop/reset the native engine and separately send TDLib `LeaveGroupCall` when leaving.

## Scope and limitations

All public ARM32 callable methods and events are represented in the example or the API reference. Read-only metadata/model constructors and properties are listed in full in the reference. Functions should be called at their appropriate lifecycle stage, not all at once. `Broadcast` exists as an enum value, but broadcast/RTMP and desktop screen sharing are not working integrations in this ARM32 build. Desktop `AudioLevelsUpdated`, encryption delegates and broadcast data callbacks are not exported by this ARM WinMD. Native persistent state can be supplied via `VoipDescriptor.PersistentState`, but this WinMD has no exported getter to retrieve it after a call. Native H264 payload types 104/105 and all supplied binaries are preserved.

The source has been type-checked against the actual ARM32 WinMD. Camera/audio/network behavior still requires testing in a UWP application on a phone; desktop compilation cannot execute ARM media code.
