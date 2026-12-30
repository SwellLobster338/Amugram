# Phase24.12 — QR login and embedded TG WS Proxy (.183, ARM32)

## Implemented
QR login is always offered on the phone-number screen, independent of the old qr_login_camera/qr_login_code experiment flags. It calls the existing TDLib RequestQrCodeAuthentication API, displays rotated links and reuses a current token. Switching back to phone entry remains available; later token updates do not force the QR screen over it. Requests are serialized and errors are shown. The QR foreground/background are explicitly black/white in both themes, and the old composition animation that could leave the code transparent has been removed. Instructions are localized for Russian and English.

TG WS Proxy is embedded in the main app, not a separate executable. An inactive entry is registered when proxy settings open, using TDLib's existing MTProto proxy type. A loopback-only listener starts only for the TDLib-selected embedded entry. The bridge authenticates the local transport with a random per-install secret and translates its obfuscated transport into Telegram WSS /apiws binary frames. Abridged, intermediate and padded intermediate transports, media DC names and test-DC paths are supported.

Changing to another proxy or direct connection closes the listener and all bridge sockets. Current selection is restored after TDLib initialization. Inactive embedded entries are not pinged. No warm pool, tray process, periodic preconnects or global websocket background timer are added. Listener/selection errors are observed; a failed selection restores the preceding TDLib choice where available. Closing the TDLib session stops the bridge.

Application identity and logos are unchanged. Native call DLLs, WebRTC and H264 104/105 are retained from .180. No front-camera/group-voice bug change is included.

## Attribution
Protocol port based on Flowseal/tg-ws-proxy revision a232472cbe2baf0a328af06a9c23904ed961e68d:
https://github.com/Flowseal/tg-ws-proxy
The MIT copyright/license ships in Assets/TgWsProxy/LICENSE.txt.
Reference sources and revision are preserved under Tools/tg-ws-proxy/upstream; no downloaded upstream code is executed by the app.

## Validation
- ARM32 main build completed successfully.
- Actual QR ViewModel methods tested with mock TDLib/UI: entry visibility, duplicate request suppression, token rotation/reuse, phone preference and error handling. XML asserts explicit QR contrast.
- Actual proxy ViewModel tests pass, including no ping of an inactive embedded entry.
- Actual protocol tests pass: NIST AES-256 CTR vector, split streams, all three transports, media/test DC selection, both cryptographic directions, packet-size limits.
- Actual service lifecycle tested with mock sockets: inactive registration creates no listener, selection starts one, refresh does not restart it, deselection closes listener/clients, stopping during bind cannot revive it.
- Real host WSS check sent an unauthenticated req_pq_multi through the actual protocol core and received a valid resPQ with the same nonce from kws2.web.telegram.org. This used no account, login token or user data. It verifies the protocol exchange on the host, not full TDLib/UWP/phone operation.
- Package .183 has the main identity and minimum OS 15063. Native DLL and logo hashes match .180; only entrypoint/Unigram.exe differs among pre-existing DLL/EXE files.
- All 610 app blockmap files and the bundle blockmap pass; bundle cryptographic signature verifies using the existing certificate. See _chat_archives/phase24.12-package-check.json.

## Phone checklist (no purchases or Premium)
Install over the main app; do not uninstall it.
1. On the sign-in screen choose QR login. In both light/dark themes confirm a black code on a white card. Scan it from another authorized Telegram device via Settings > Devices > Link Desktop Device. If two-step verification is enabled, complete its normal password step.
2. Before scanning, return to phone-number entry and open QR again. Leave the QR screen open briefly and confirm the token still scans after rotation. Use a device already at login or the add-account flow; there is no need to log out your working account merely to inspect the UI.
3. Proxy settings: select TG WS Proxy. Confirm chats load, send a free text to Saved Messages, load a photo and download a file. Close/reopen the app and confirm this proxy remains selected and connects.
4. Select direct connection or another proxy; confirm normal connection. For diagnostic inspection, LocalState/PortStartup.txt records listener start only when embedded TG WS Proxy is selected; no new listener start should appear for inactive settings navigation.
5. Briefly recheck a private audio/video call and profile navigation. No Premium or gift purchases are required.

## Limits
This is the basic embedded transport, not all Flowseal desktop features: CF Worker/custom-domain configuration, fake TLS and direct TCP fallback are not ported. If the Telegram WSS endpoints are blocked, reject the connection or redirect unexpectedly, this mode can fail; switch to another proxy/direct connection. Full account login, media across all DCs, old Mobile TLS and native TDLib-to-loopback integration require phone confirmation.
QR phone UI and login/password completion likewise need phone testing. Native calls and the camera-less voice-channel report are outside this change.
