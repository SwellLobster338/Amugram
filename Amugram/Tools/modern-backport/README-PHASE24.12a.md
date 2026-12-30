# Phase24.12a — embedded TG WS Proxy listener compatibility (.184)

The supplied .183 screenshot reports E_ILLEGAL_METHOD_CALL / 0x8000000E while selecting the embedded proxy. No phone exception stack was supplied, so the exact failing WinRT member is not established.

Replaces the embedded loopback StreamSocketListener and its local StreamSocket streams with System.Net.Sockets TcpListener/TcpClient and NetworkStream. The listener binds exclusively to IPAddress.Loopback; no LAN or public listener is added. TDLib still uses the same saved entry and secret. Telegram WSS and the verified MTProto protocol core remain unchanged.

The accept loop observes exceptions. Disabling or changing proxy stops the accept loop, closes every accepted client and disposes the remote websocket. Cancellation closes the TCP socket, including a stalled handshake. Diagnostics distinguish local binding, local MTProto init receipt and remote WSS connection. No listener or connection pool starts while inactive.

Validation: ARM32 build passed. A real host TCP listener/accept lifecycle test passed, verifying loopback-only binding, inactive registration, enabled refresh, close on deselection and same-port retry; the per-connection protocol bridge was stubbed in this lifecycle test. Actual protocol tests pass. Packaged native DLLs match .183 and all app blockmap files verify. Phone confirmation remains required; this is a replacement of the implicated listener path, not proof of the precise original HRESULT cause.

Install over .183, open Proxy settings and select TG WS Proxy. Confirm no popup, chats connect and a photo/file loads. Switch to direct or another proxy, then select TG WS Proxy again. Restart with it selected and verify reconnection.
If it still fails, send LocalState/PortLastUnhandled.txt and PortStartup.txt immediately after the attempt; the exception boundary and added stage markers distinguish listener, handshake and WSS failures.
No logout, purchases or Premium are needed. QR login and native calls are unchanged.
