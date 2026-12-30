# Phase24.16 — shared chat loading and idle UI work

Changes in .202:
- Concurrent requests for an empty chat list now await one shared TDLib LoadChats request. Main/archive are independent. Known rows remain available immediately while the rest loads. Failure releases the guard so retry is possible; a 404 marks that list complete.
- The root authorization watchdog now stops in public Debug packages as well as Release: once current navigation and measured content are ready, or after its original 20-second bound. Startup file logging remains enabled.
- Chat translation moved from the persistent banner into the chat ellipsis menu, with a world icon and localized label. Existing manual activation, permission/Premium checks and language settings remain.
- The translation timer only runs in an active chat with manually enabled translation. Disabled/secret/unloaded chats remain idle. Timer ticks no longer rebuild toolbar controls.

Validation: ARM32 managed build; actual loader with mock TDLib covers shared requests, parallel lists, immediate cache, update ordering, exhaustion and failure retry; actual translation lifecycle methods with UI mocks cover enabling/disabling/unloading; chat UI threading, startup activation/layout/first-frame, QR and message translation regression checks. Native DLL/WinMD bytes are verified unchanged from .191, including the camera fixes; ARM32 WebRTC and H264 payload types 104/105 preserved.

Device checklist (no purchases or Premium):
1. Update the existing installation; keep the account and database. Time launch until the chat list appears, then until opening an existing chat displays messages.
2. Close and relaunch twice after initial synchronization finishes. Compare against .201 on the same phone and network. Check whether Updating eventually ends and whether the phone continues heating while idle.
3. Open a personal chat, channel and group. Scroll the main list and archive; check that cached rows remain visible and further rows load.
4. Confirm Translate chat is in the ellipsis menu with its icon, and that no permanent translation bar takes space. Per-message translation remains available without Premium. Do not buy Premium just to test automatic translation.
5. Check an existing voice/video call and camera toggle.
6. If delay/Updating persists, send PortStartup.txt, PortStartupPrevious.txt and tdlib_log.txt after the slow second launch, and record the two timings from step 1 plus the selected proxy mode.

Limits: these checks prove removal of duplicate loading and unnecessary UI polling; they do not measure physical-device CPU, temperature, network synchronization or the entire minute-long delay. No claim that the full startup issue is solved until device verification. Channel direct-message topic navigation is unchanged in this focused performance package; its reported merged history still needs follow-up.

Backup: _chat_archives/phase24.16-before.zip. Previous .201 package remains available for comparison/rollback subject to Windows package version rules.
