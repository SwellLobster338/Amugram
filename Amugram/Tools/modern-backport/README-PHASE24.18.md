# Phase24.18 — responsive chat rows, archive cache and live tile

Changes:
- Available cached chat rows are returned immediately even during the first shared LoadChats request. The request still starts, so the ordered cache continues filling. Rows arriving through position/new-chat updates can populate the first page immediately in descending order, bounded to 20 rows.
- Chat order updates no longer await the paging mutex held across a network request. All collection mutations remain on the UI dispatcher. Paging operations retain their own serialization; existing rows stay usable while further pages load.
- The archive header uses a cache-only PeekChatList for up to six names and total/unread counts. Rendering its label no longer initiates a separate 20-chat network load.
- Square 71/150/310 logo variants are cropped to their alpha bounds and stretched to their existing canvas sizes, including all scale variants. Wide artwork and login logo are unchanged. Windows can cache previous tile images; repin once.
- Live tile uses the existing unread badge count plus a bounded system queue of five recent notification previews. Medium/wide/large tiles have sender/chat title and message text; the small tile retains icon and badge. No custom polling, network/image fetches or timers added.
- Tile previews follow global and per-chat/scope preview settings. Secret/locked notifications use generic text. Reading a chat removes its previews; zero unread clears the queue. Locking, disabling previews, settings changes and suspending a passcode-enabled app clear preview text. Badge updates with unchanged count are skipped.

Evidence: .206 PortStartup (4).txt shows the first main LoadChats request taking 40029 ms and archive load taking 27843 ms; later archive request took 134312 ms before Error. These are native request completion durations, not proof of a specific VPN fault. Connection is direct with a VPN on the Wi-Fi router, according to the user. The 4.4-second initial native logging call remains separate; skipping tag queries did not remove it. This package addresses avoidable UI blocking and competing cosmetic archive loads, without claiming it accelerates remote response times.

Checks: ARM32 build; actual shared loader/partial-page/cache-only preview tests; actual incoming-row bootstrap and membership ordering methods; serialized UI paging; lazy list constructors; actual live-tile XML/queue/cleanup and preview rules with mocks; square assets reach all canvas edges and remain under 200 KiB. Package blockmaps/signature/identity checked; native DLL/WinMD bytes reused unchanged. Existing voice/group/video calls, ARM32 WebRTC, H264 PT104/105 and camera fallback retained.

Device checklist, no purchases or Premium:
1. UPDATE the separate Amugram .206 installation. This package uses the same SwellLobster338.Amugram identity; no new login should be necessary.
2. Close/reopen twice after initial synchronization finishes. Check first visible rows and whether existing chats remain tappable while more rows load. Switch folders, return to main, open archive and scroll several pages. Send the new PortStartup.txt if a page stays blank.
3. Unpin/repin Amugram once. Check small, medium and wide tile sizes; enable live tile in the Start tile menu where available.
4. Send ordinary text messages from another account while the target chat is closed. Check unread badge, medium/wide preview and rotation; read the chat and confirm preview cleanup. Compare foreground and suspended/background delivery.
5. Disable notification preview and send another message; test passcode lock too. Tile must show generic content without sender/text. No secret-message content should appear.
6. Check a normal voice/video call and camera toggle.

Limits: phone timing, network/VPN sync latency and temperature still require device testing. Tiles update when the existing TDLib/push notification pipeline receives events; this change does not add an independent delivery service or guarantee notification delivery with the app terminated. WNS registration/delivery for the newly named package needs real-device verification. Windows controls rotation and may delay display. Tile text is held only in a small in-memory queue and handed to Windows with a 24-hour expiration; no account message database or new network traffic is introduced.

Windows tile formats: https://learn.microsoft.com/en-us/windows/uwp/launch-resume/create-adaptive-tiles
Backup: _chat_archives/phase24.18-before.zip.
