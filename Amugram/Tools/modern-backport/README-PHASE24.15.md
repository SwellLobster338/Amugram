# Phase24.15 — tiles, login and startup presentation

- Enlarged the artwork for small, medium and large square tiles; wide tiles use a dedicated crop that keeps the complete plane and mountains.
- Restored the original blue Telegram vector logo on both phone and QR login surfaces.
- The managed startup overlay uses the same Amugram splash resource as application startup.
- The root splash waits for the current nonblank page to have a measured layout. Receiving an authorization state without visible content no longer hides it. This corrects the empty interval, without claiming faster TDLib initialization.
- PublisherDisplayName is SwellLobster338 in the application manifests and Store association metadata. Installed package identity and signing publisher remain unchanged.

Checks: ARM32 build, startup activation, first-frame gate, QR login, actual root presentation methods with UWP event/layout stubs; package blockmaps, publisher metadata, dimensions and packaged asset bytes; native DLL/WinMD hashes unchanged.

Device checklist (no Premium or purchases):
1. Update the existing installation and confirm publisher SwellLobster338.
2. Unpin and pin the main tile once if Windows still shows its cached image. Check small, medium and wide sizes (large square where supported).
3. Cold-start the app: Amugram should remain through startup until a real page appears; there should be no bare menu on a black screen. Initialization may still take several seconds.
4. Check Telegram's blue circle on phone login and QR login; check QR on both themes using an unused account slot.
5. Open chats and profiles and check a voice/video call. Existing ARM32 native components are reused.

Backup: _chat_archives/phase24.15-branding-before.zip. Runtime timing and Windows tile/installer cache behavior still require device verification.
