# Phase24.12b — embedded TG WS Proxy WebSocket lifecycle (.185)

The supplied .184 PortStartup stack identifies the exact 0x8000000E source:
MessageWebSocket.remove_MessageReceived during BridgeConnection.Dispose/Stop.
The loopback listener accepts TDLib's MTProto init on the phone. Replacing the
listener in .184 did not fix the WebSocket teardown failure. There is no WSS
connection success in the supplied phone trace; the original connection failure
was masked by cleanup.

This update replaces direct MessageWebSocket events with task-based
ClientWebSocket send/receive. Shutdown cancels both directions, aborts the socket
and closes TCP, with idempotent disposal. Connect attempts record their original
exceptions (endpoint/DC, no credentials or MTProto bytes) in PortStartup.txt.
Incoming data awaits TCP writes instead of creating an unbounded event task queue.
Binary frames and packets retain the existing 4 MiB bounds. Only the selected
proxy runs; switching away closes its listener and active connections.

Validation: ARM32 build passed. A host test compiles the actual complete service
and protocol source, uses real loopback TCP and ClientWebSocket, and receives a
real Telegram resPQ response matching the request nonce. Fragmented init/packet,
disable/re-enable, active socket shutdown and stalled-handshake shutdown pass.
WinRT crypto and app settings/TDLib are host adapters, so this does not prove
Windows 10 Mobile TLS/network behavior. All packaged native DLLs match .184.
All app blockmap hashes and bundle signature are checked before distribution.

Device checklist (no Premium or purchases):
1. Install over .184 without logging out. Select TG WS Proxy.
2. Check chats update and send a text to Saved Messages; open a photo.
3. Switch to direct/another proxy and back. Restart with TG WS Proxy selected.
4. If unavailable, provide PortStartup.txt immediately after selection:
   WSS connecting / WSS connect failed now preserves the original connection error.

No WebRTC/native call binaries, H264 payload types, QR login or icons were changed.
The basic port still excludes desktop custom endpoint/CF Worker configuration,
fake-TLS and TCP fallback. No claim of all-DC or phone connectivity verification.
