# Phase24.12d — standard Flowseal CF fallback (.187)

The supplied .186 PortStartup trace has no successful remote TCP connection:
both the direct Telegram IP and Telegram hostname time out before TLS. The user
confirms desktop Flowseal works in the same network. This does not itself prove
an ISP block rather than a Mobile socket issue.

Adds the standard CF fallback already enabled by default in upstream Flowseal.
Every base domain is decoded from the exact pinned upstream config.py list;
Test-Routes.ps1 verifies all 20 names and their order. No developer-owned or
custom endpoints are added. The current official GitHub list matches this snapshot.

Source:
https://github.com/Flowseal/tg-ws-proxy/blob/a232472cbe2baf0a328af06a9c23904ed961e68d/proxy/config.py
https://github.com/Flowseal/tg-ws-proxy/blob/a232472cbe2baf0a328af06a9c23904ed961e68d/proxy/bridge.py
https://github.com/Flowseal/tg-ws-proxy/blob/main/.github/cfproxy-domains.txt

Routing: direct Telegram WebSocket/IP first, then kws<dc>.<Flowseal CF domain>
at /apiws. The successful route is preferred on subsequent connections; a failed
preferred route is discarded. CF candidates rotate without background probing.
The user explicitly authorized the GitHub behavior after the permission review.
MTProto traffic stays encrypted to Telegram; CF operators can observe the phone's
network address and traffic metadata. No plaintext messages or account credentials
are sent by diagnostic tests or added to startup logs.

Only an enabled TG WS Proxy starts the bridge. No domain-list refresh, preconnect,
warm pool, helper process or idle ping is added. Switching away closes all clients,
the remote transport and listener. Test DCs never use production CF routes.

Mobile limits: direct attempts 3 seconds each, CF attempts 6 seconds each and an
overall 60-second setup deadline, avoiding indefinite retries on low-memory phones.
Existing frame/message bounds and certificate validation remain enabled.

Validation:
- ARM32 build succeeds with existing native libraries.
- Actual full service/protocol/raw WebSocket code receives matching Telegram
  resPQ replies through official CF domains for DC2 and DC4 on the host.
  Direct routes are deliberately rejected by the host TLS adapter to exercise
  real fallback. No user account or login is involved.
- Successful route preference, duplicate suppression, failed preferred route
  eviction, fragmented local input, disable/re-enable and stalled-handshake
  shutdown pass.
- Actual HTTP upgrade/frame tests and exact upstream domain provenance pass.
- Every packaged DLL matches .186; only the managed entrypoint changes.
- Package blockmap hashes and cryptographic bundle signature are verified.

Device checklist (no logout/Premium/purchases):
Install over .186. Select TG WS Proxy and allow up to 60 seconds for first setup.
Verify chat updates, a text to Saved Messages and photo loading. Switch to another
proxy then back, and restart with TG WS Proxy enabled. If unavailable, send fresh
PortStartup.txt after selection; CF route + TCP/TLS/WebSocket stages are logged.

Host TLS tests use SslStream; the phone uses WinRT StreamSocket. Phone connectivity
and all-DC/media traffic still require device confirmation. This is a snapshot of
the official domain list; automatic updates, custom CF workers, H2 media transport,
fake TLS and raw TCP fallback remain outside this port. QR login, icons, native
calls, ARM32 WebRTC and H264 PT 104/105 are unchanged.
