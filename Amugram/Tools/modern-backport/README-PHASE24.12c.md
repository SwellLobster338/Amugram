# Phase24.12c — Flowseal direct-IP TLS/WebSocket route (.186)

The supplied .185 PortStartup trace shows successful loopback MTProto init and
repeated 10-second ClientWebSocket connection cancellation for kws2.web.telegram.org.
There is no successful remote WSS connection. The original WinRT event teardown
exception is absent. The timeout does not prove DNS blocking or a TLS failure.

Comparison with pinned Flowseal revision a232472c reveals an omitted default
route: production DC2/DC4 use 149.154.167.220 while retaining their Telegram
domain as the TLS validation hostname and HTTP Host. This update implements that
route first, then tries the ordinary hostname. DC203 maps to DC2. Test DCs do not
use this production redirect; other DCs and media domain variants remain separate.

Windows 10 Mobile uses StreamSocket TCP connection, then UpgradeToSslAsync(Tls12,
validation hostname), followed by a bounded RFC6455 binary handshake/transport.
Certificate validation is not bypassed. No WinRT WebSocket event subscriptions,
unselected listeners, warm pools, external program or background domain refresh
is introduced. Logs identify TCP, TLS authentication and WebSocket upgrade stages.
Each connection attempt has a 10-second deadline and deselection closes transport.

WebSocket code checks status 101, accept SHA1, Upgrade/Connection/binary protocol;
rejects extensions, reserved/masked server frames, invalid fragmentation/control
frames and oversized frames/messages. Client frames are masked, writes serialized,
ping receives pong, fragmented reads stream to local TCP with backpressure.
Read-ahead after the HTTP header remains available to frame parsing.

Validation:
- ARM32 build succeeds with existing native dependencies.
- Actual complete bridge receives Telegram resPQ with matching nonce over both
  direct-IP DC2 and DC4 routes on the host, including fragmented local init/packet
  and disable/re-enable/stalled-handshake shutdown.
- Actual parser/frame tests cover HTTP status/accept/headers/subprotocol/extensions,
  HTTP read-ahead, split reads, fragmentation, ping/pong/close, size bounds, masked
  writes at 0/125/126/65535/65536 bytes and DC/test routing.
- All packaged DLLs match .185; only the managed entrypoint changes.
- App blockmap hashes and the bundle cryptographic signature are checked.

Host TLS tests use a certificate-validating SslStream adapter; the phone build uses
the compiled WinRT adapter. Host success does not establish Mobile network/TLS
success, all-DC media access or full parity with desktop Flowseal.

Device checklist: install over .185 without logout. Select TG WS Proxy, wait about
20 seconds, verify chat updates/text to Saved Messages/photo loading. Switch to
another proxy and back; restart with TG WS Proxy selected. If unavailable, send
PortStartup.txt immediately after the attempt. The TCP/TLS/upgrade phase identifies
where the attempt fails. No purchases, Premium or call changes are needed.

Still excluded: CF Worker/custom-domain configuration, fake TLS and TCP fallback.
No changes to QR login, icons, native calls, WebRTC or H264 payload negotiation.

Sources: pinned upstream config.py, pool.py and raw_websocket.py under ../tg-ws-proxy/upstream.
Windows TLS adapter API: https://learn.microsoft.com/en-us/uwp/api/windows.networking.sockets.streamsocket.upgradetosslasync
